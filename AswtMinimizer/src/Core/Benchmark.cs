using System.Diagnostics;

namespace Aswt.Core;

public sealed class BenchConfig
{
    public int NVars { get; init; }
    public double Density { get; init; }
    public int Instances { get; init; } = 20;
}

public readonly record struct BenchProgress(int Done, int Total, string Text);

public sealed class BenchRow
{
    public int NVars { get; init; }
    public double Density { get; init; }
    public double AvgMinterms { get; set; }
    public double AvgPrimes { get; set; }
    public double QmUs { get; set; }
    public double GreedyUs { get; set; }
    public double ExactUs { get; set; }
    public double MaxExactUs { get; set; }
    public double AvgGreedyTerms { get; set; }
    public double AvgExactTerms { get; set; }
    public int GreedyWorseCount { get; set; }
    public int Total { get; set; }
    public int Planned { get; set; } = 20;
    public double GreedyWorsePercent => Total == 0 ? 0 : 100.0 * GreedyWorseCount / Total;
}

/// <summary>Генератор случайных булевых функций и матриц для экспериментов.</summary>
public static class FunctionGenerator
{
    public static List<int> RandomMinterms(int nVars, double density, Random rng)
    {
        int universe = 1 << nVars;
        var list = new List<int>();
        // гарантируем непустоту и неполноту функции
        do
        {
            list.Clear();
            for (int m = 0; m < universe; m++)
                if (rng.NextDouble() < density) list.Add(m);
        } while (list.Count == 0 || list.Count == universe);
        return list;
    }
}

/// <summary>
/// Экспериментальное сравнение алгоритмов: время построения сокращённой ДНФ,
/// время жадного и точного поиска покрытия, а также качество результата.
/// </summary>
public static class Benchmark
{
    public static List<BenchRow> Run(IEnumerable<BenchConfig> configs, int seed = 12345,
        IProgress<BenchProgress>? progress = null, System.Threading.CancellationToken token = default)
    {
        // прогрев JIT, чтобы первый замер не искажал статистику
        _ = Minimizer.Run(4, new[] { 1, 2, 3, 9, 10, 12, 13, 14 });

        var rng = new Random(seed);
        var rows = new List<BenchRow>();
        var configList = configs.ToList();
        int totalTasks = configList.Sum(c => c.Instances);
        int doneTasks = 0;

        foreach (var cfg in configList)
        {
            var row = new BenchRow { NVars = cfg.NVars, Density = cfg.Density, Total = cfg.Instances, Planned = cfg.Instances };
            double sumMinterms = 0, sumPrimes = 0, sumQm = 0, sumGreedy = 0, sumExact = 0;
            double sumGreedyTerms = 0, sumExactTerms = 0;
            int worse = 0;
            int count = 0;

            for (int k = 0; k < cfg.Instances; k++)
            {
                token.ThrowIfCancellationRequested();
                progress?.Report(new BenchProgress(doneTasks + k + 1, totalTasks,
                    $"n = {cfg.NVars}: задача {k + 1} из {cfg.Instances}"));
                var minterms = FunctionGenerator.RandomMinterms(cfg.NVars, cfg.Density, rng);

                var sw = Stopwatch.StartNew();
                var primes = QuineMcCluskey.PrimeImplicants(cfg.NVars, minterms);
                sw.Stop();
                double qmMs = sw.Elapsed.TotalMilliseconds;
                if (primes.Count == 0) continue;

                var matrix = new CoverMatrix(cfg.NVars, primes, minterms);

                sw.Restart();
                var greedy = GreedyCover.Solve(matrix);
                sw.Stop();
                double greedyMs = sw.Elapsed.TotalMilliseconds;

                sw.Restart();
                var exact = ExactCover.Solve(matrix, CoverMode.LiteralsFirst, TimeSpan.FromSeconds(2));
                sw.Stop();
                double exactMs = sw.Elapsed.TotalMilliseconds;

                if (!greedy.Complete || exact.Rows.Count == 0 || !exact.Proven) continue;

                sumMinterms += minterms.Count;
                sumPrimes += primes.Count;
                sumQm += qmMs;
                sumGreedy += greedyMs;
                sumExact += exactMs;
                if (exactMs * 1000.0 > row.MaxExactUs) row.MaxExactUs = exactMs * 1000.0;
                sumGreedyTerms += greedy.Terms;
                sumExactTerms += exact.Terms;
                if (greedy.Literals > exact.Literals) worse++;
                count++;
            }

            doneTasks += cfg.Instances;
            if (count == 0) continue;
            row.AvgMinterms = sumMinterms / count;
            row.AvgPrimes = sumPrimes / count;
            row.QmUs = sumQm / count * 1000.0;
            row.GreedyUs = sumGreedy / count * 1000.0;
            row.ExactUs = sumExact / count * 1000.0;
            row.AvgGreedyTerms = sumGreedyTerms / count;
            row.AvgExactTerms = sumExactTerms / count;
            row.GreedyWorseCount = worse;
            row.Total = count;
            rows.Add(row);
        }

        return rows;
    }

    /// <summary>
    /// Поиск контрпримера: функции, на которой жадный алгоритм даёт строго
    /// больше букв, чем точный. Нужен для демонстрации проблемы в отчёте.
    /// </summary>
    public static (int NVars, List<int> Minterms, int GreedyTerms, int GreedyLiterals,
        int ExactTerms, int ExactLiterals)? FindGreedyFailure(int nVars, int attempts, int seed = 1)
    {
        var rng = new Random(seed);
        for (int k = 0; k < attempts; k++)
        {
            double density = 0.25 + rng.NextDouble() * 0.5;
            var minterms = FunctionGenerator.RandomMinterms(nVars, density, rng);
            var primes = QuineMcCluskey.PrimeImplicants(nVars, minterms);
            if (primes.Count == 0) continue;
            var matrix = new CoverMatrix(nVars, primes, minterms);
            var greedy = GreedyCover.Solve(matrix);
            var exact = ExactCover.Solve(matrix, CoverMode.LiteralsFirst, TimeSpan.FromSeconds(2));
            if (!greedy.Complete || exact.Rows.Count == 0 || !exact.Proven) continue;
            if (greedy.Literals > exact.Literals && greedy.Terms >= exact.Terms)
                return (nVars, minterms, greedy.Terms, greedy.Literals, exact.Terms, exact.Literals);
        }
        return null;
    }
}
