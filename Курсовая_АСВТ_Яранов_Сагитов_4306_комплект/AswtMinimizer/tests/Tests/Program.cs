using System.Diagnostics;
using System.Text;
using Aswt.Core;

namespace Aswt.Tests;

internal static class Program
{
    private static int _failures;

    private static void Check(bool condition, string message)
    {
        if (condition) return;
        _failures++;
        Console.WriteLine("  FAIL: " + message);
    }

    /// <summary>Полный эксперимент для отчёта: замеры по n и плотности, выгрузка в CSV.</summary>
    private static void RunBench(string path, int instances, double density, int seed = 12345)
    {
        var rows = new List<BenchRow>();
        foreach (double dens in new[] { density })
        {
            var configs = new List<BenchConfig>();
            for (int n = 3; n <= 8; n++)
                configs.Add(new BenchConfig { NVars = n, Density = dens, Instances = instances });
            rows.AddRange(Benchmark.Run(configs, seed: seed));
        }

        var sb = new StringBuilder();
        sb.AppendLine("n;density;minterms;primes;qm_us;greedy_us;exact_us;exact_max_us;greedy_terms;exact_terms;greedy_worse_percent;instances;planned");
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var r in rows)
            sb.AppendLine(string.Join(';',
                r.NVars, r.Density.ToString("F1", inv), r.AvgMinterms.ToString("F1", inv), r.AvgPrimes.ToString("F1", inv),
                r.QmUs.ToString("F2", inv), r.GreedyUs.ToString("F2", inv), r.ExactUs.ToString("F2", inv),
                r.MaxExactUs.ToString("F2", inv),
                r.AvgGreedyTerms.ToString("F2", inv), r.AvgExactTerms.ToString("F2", inv),
                r.GreedyWorsePercent.ToString("F1", inv), r.Total, r.Planned));
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        Console.WriteLine("saved " + path);

        foreach (var r in rows)
            Console.WriteLine($"{r.NVars} d={r.Density:F1} min={r.AvgMinterms:F0} primes={r.AvgPrimes:F0} " +
                              $"qm={r.QmUs:F1} g={r.GreedyUs:F1} e={r.ExactUs:F1} worse={r.GreedyWorsePercent:F0}%");
    }

    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length > 0 && args[0] == "find")
        {
            FindExamples();
            return 0;
        }
        if (args.Length > 1 && args[0] == "bench")
        {
            RunBench(args[1], args.Length > 2 ? int.Parse(args[2]) : 30, args.Length > 3 ? double.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture) : 0.5,
                args.Length > 4 ? int.Parse(args[4]) : 12345);
            return 0;
        }

        var sw = Stopwatch.StartNew();

        Console.WriteLine("=== 1. Эталонные примеры ===");
        TestKnownExamples();

        Console.WriteLine("=== 2. Сверка точного алгоритма с полным перебором ===");
        TestAgainstBruteForce();

        Console.WriteLine("=== 3. Сверка с методом Петрика ===");
        TestAgainstPetrick();

        Console.WriteLine("=== 4. Проверка эквивалентности ДНФ ===");
        TestEquivalence();

        Console.WriteLine("=== 5. Критерий «по числу импликант»: сверка с перебором ===");
        TestTermsFirst();

        Console.WriteLine("=== 6. Среда ЛЗС: микротакты, обрамление и вычеркивание ===");
        TestLzsEnvironment();

        Console.WriteLine("=== 7. Поиск контрпримера для алгоритма ЛЗС ===");
        TestCounterexample();

        Console.WriteLine("=== 8. Быстрый замер производительности ===");
        TestPerformance();

        Console.WriteLine();
        Console.WriteLine(_failures == 0 ? "ВСЕ ТЕСТЫ ПРОЙДЕНЫ" : $"ОШИБОК: {_failures}");
        Console.WriteLine($"Время: {sw.Elapsed.TotalSeconds:F2} с");
        return _failures == 0 ? 0 : 1;
    }

    /// <summary>Поиск наглядных контрпримеров, где жадный алгоритм даёт больше термов.</summary>
    private static void FindExamples()
    {
        var rng = new Random(123);
        var seen = new HashSet<string>();
        int printed = 0;
        for (int n = 4; n <= 5 && printed < 12; n++)
        {
            for (int k = 0; k < 200000 && printed < 12; k++)
            {
                var minterms = FunctionGenerator.RandomMinterms(n, 0.25 + rng.NextDouble() * 0.55, rng);
                var primes = QuineMcCluskey.PrimeImplicants(n, minterms);
                if (primes.Count < 4 || primes.Count > 12) continue;
                var matrix = new CoverMatrix(n, primes, minterms);
                var greedy = GreedyCover.Solve(matrix);
                var exact = ExactCover.Solve(matrix, CoverMode.TermsFirst, TimeSpan.FromSeconds(2));
                if (!greedy.Complete || exact.Rows.Count == 0 || !exact.Proven) continue;
                if (greedy.Terms <= exact.Terms) continue;

                string key = string.Join(",", minterms);
                if (!seen.Add(key)) continue;

                Console.WriteLine($"n={n}; Σ({key}); импликант={primes.Count}; " +
                                  $"ЛЗС={greedy.Terms} импликант/{greedy.Literals} букв; " +
                                  $"точный={exact.Terms}/{exact.Literals}");
                Console.WriteLine("  строки:");
                for (int i = 0; i < primes.Count; i++)
                {
                    var cols = string.Join(",", matrix.RowMasks[i].Indices());
                    Console.WriteLine($"    R{i}: {primes[i].ToConjunction(n)}  -> [{cols}]");
                }
                Console.WriteLine("  шаги ЛЗС:");
                foreach (var s in greedy.Steps)
                    Console.WriteLine($"    столбец {s.Column} (единиц {s.ColumnOnes}) -> строка {s.ChosenRow}, закрыто {s.CoveredNow}, осталось {s.Remaining}");
                Console.WriteLine("  точное решение: " + string.Join(",", exact.Rows));
                Console.WriteLine();
                printed++;
            }
        }
        if (printed == 0) Console.WriteLine("не найдено");
    }

    private static void TestKnownExamples()
    {
        // пример 1: f = Σ(1,3,4,5,7); проверяем минимальность сверкой с перебором
        var r1 = Minimizer.Run(3, new[] { 1, 3, 4, 5, 7 });
        var bf1 = BruteForce(r1.Matrix!);
        Console.WriteLine($"  f=Σ(1,3,4,5,7): сокращённая = {r1.PrimeFormula}");
        Console.WriteLine($"                 минимальная = {r1.MinimalFormula} ({r1.Exact!.Terms} импликант, {r1.Exact.Literals} букв)");
        Check(r1.Exact.Literals == bf1.literals && r1.Exact.Terms == bf1.terms, "пример 1: расходится с перебором");

        // пример 2: f = Σ(0,1,3,5,6,7)
        var r2 = Minimizer.Run(3, new[] { 0, 1, 3, 5, 6, 7 });
        var bf2 = BruteForce(r2.Matrix!);
        Console.WriteLine($"  f=Σ(0,1,3,5,6,7): минимальная = {r2.MinimalFormula} ({r2.Exact!.Terms} импликант, {r2.Exact.Literals} букв)");
        Check(r2.Exact.Literals == bf2.literals && r2.Exact.Terms == bf2.terms, "пример 2: расходится с перебором");

        // функция «исключающее или» от 2 переменных: минимальная ДНФ 4 буквы
        var r3 = Minimizer.Run(2, new[] { 1, 2 });
        Console.WriteLine($"  XOR: минимальная = {r3.MinimalFormula} ({r3.Exact!.Literals} букв)");
        Check(r3.Exact.Literals == 4, "XOR: ожидалось 4 буквы");

        // быстрый режим: точный поиск отключён
        var rFast = Minimizer.Run(4, new[] { 1, 2, 3, 9, 10, 12, 13, 14 }, withExact: false);
        Console.WriteLine($"  быстрый режим: Exact=null, формула = {rFast.MinimalFormula}");
        Check(rFast.Exact == null, "быстрый режим: точный результат должен отсутствовать");
        Check(rFast.MinimalFormula == rFast.GreedyFormula, "быстрый режим: формула должна совпадать с ЛЗС");
        Check(rFast.GreedyMs >= 0, "быстрый режим: время ЛЗС должно измеряться");

        // константа 1
        var r4 = Minimizer.Run(3, Enumerable.Range(0, 8).ToArray());
        Console.WriteLine($"  f=1: минимальная = {r4.MinimalFormula} ({r4.Exact!.Terms} импликанта)");
        Check(r4.Exact.Terms == 1 && r4.Exact.Literals == 0, "константа 1: ожидалась одна импликанта без букв");
    }

    /// <summary>Перебор с лексикографическим критерием: сначала число термов, затем буквы.</summary>
    private static (int terms, int literals) BruteForceTermsFirst(CoverMatrix m)
    {
        int n = m.Rows.Count;
        int bestTerms = int.MaxValue, bestLit = int.MaxValue;
        for (long mask = 1; mask < (1L << n); mask++)
        {
            var covered = new BitSet(m.ColumnCount);
            int lit = 0, terms = 0;
            for (int i = 0; i < n; i++)
            {
                if ((mask & (1L << i)) == 0) continue;
                covered.OrInPlace(m.RowMasks[i]);
                lit += m.Rows[i].Literals;
                terms++;
            }
            if (!covered.Equals(m.AllColumns)) continue;
            if (terms < bestTerms || (terms == bestTerms && lit < bestLit))
            {
                bestTerms = terms;
                bestLit = lit;
            }
        }
        return (bestTerms, bestLit);
    }

    private static void TestTermsFirst()
    {
        var rng = new Random(31);
        int cases = 0;
        for (int n = 3; n <= 6; n++)
        {
            for (int k = 0; k < 40; k++)
            {
                var minterms = FunctionGenerator.RandomMinterms(n, 0.25 + rng.NextDouble() * 0.5, rng);
                var primes = QuineMcCluskey.PrimeImplicants(n, minterms);
                if (primes.Count == 0 || primes.Count > 14) continue;
                var matrix = new CoverMatrix(n, primes, minterms);
                var exact = ExactCover.Solve(matrix, CoverMode.TermsFirst);
                var (bt, bl) = BruteForceTermsFirst(matrix);
                Check(exact.Terms == bt, $"«по числу импликант» n={n}: импликанты {exact.Terms} != перебор {bt}");
                Check(exact.Literals == bl, $"«по числу импликант» n={n}: буквы {exact.Literals} != перебор {bl}");
                cases++;
            }
        }
        Console.WriteLine($"  проверено случаев: {cases}");
    }


    /// <summary>Проверка среды ЛЗС: микротакты, обрамление, нули, маски и итоговое покрытие.</summary>
    private static void TestLzsEnvironment()
    {
        var r = Minimizer.Run(4, new[] { 1, 2, 3, 9, 10, 12, 13, 14 }, withExact: false);
        var env = new LzsEnvironment(r.Matrix!);
        Check(env.UncoveredCount == 8, "ЛЗС: в начале должно быть 8 незакрытых столбцов");
        Check(env.Phase == LzsPhase.ColumnSearch, "ЛЗС: сначала должна идти фаза поиска столбца");
        Check(env.ColumnMask.All(x => x), "ЛЗС: в начале MX должна быть единичной");

        // первый микротакт фазы столбцов: по одной единице в каждом активном столбце
        Check(env.Step(), "ЛЗС: первый микротакт должен выполняться");
        Check(env.ClocksElapsed == 1, "ЛЗС: один вызов Step должен быть одним микротактом");
        Check(env.LastCrossedOnes.Count > 0, "ЛЗС: в первом микротакте должны вычеркиваться единицы");
        Check(env.LastCrossedOnes.All(x =>
                env.Elements[x.Row, x.Col].Bit &&
                env.Elements[x.Row, x.Col].UpperTrigger == 1),
            "ЛЗС: вычеркиваться должны именно единицы верхнего слоя");
        Check(env.Phase == LzsPhase.ColumnSearch && env.SelectedColumn < 0,
            "ЛЗС: после первого микротакта столбец ещё не должен быть выбран");

        // доводим фазу столбцов до срабатывания нижнего обрамления
        int guard = 0;
        while (env.SelectedColumn < 0 && guard++ < 100)
            env.Step();
        Check(env.SelectedColumn >= 0, "ЛЗС: нижнее обрамление должно выбрать столбец");
        Check(env.Phase == LzsPhase.RowSearch, "ЛЗС: после выбора столбца должна идти фаза строки");
        Check(env.ColumnExtra[env.SelectedColumn], "ЛЗС: выбранный столбец должен иметь сработавший нижний элемент");
        Check(env.Candidates.Count > 0, "ЛЗС: после выбора столбца должны появиться кандидаты строк");
        Check(Enumerable.Range(0, env.Rows).Count(x => env.RowMask[x]) == env.Candidates.Count,
            "ЛЗС: маска MY должна содержать ровно кандидатов строк");

        // фаза строки: вычёркиваются нули, их состояние меняется, но единицами они не становятся
        env.Step();
        Check(env.LastCrossedZeros.Count > 0, "ЛЗС: в фазе строки должны вычеркиваться нули");
        Check(env.LastCrossedZeros.All(x =>
                !env.Elements[x.Row, x.Col].Bit &&
                env.Elements[x.Row, x.Col].LowerTrigger == 1 &&
                !env.Elements[x.Row, x.Col].Struck),
            "ЛЗС: у вычеркнутого нуля должен меняться нижний слой, а не становиться единицей");

        // полный автоматический проход
        var env2 = new LzsEnvironment(r.Matrix!);
        env2.RunAll();
        Check(env2.IsComplete, "ЛЗС: проход должен закрыть все столбцы");
        Check(env2.Phase == LzsPhase.Complete, "ЛЗС: после прохода среда должна быть завершена");
        Check(env2.Steps.Count == 5, $"ЛЗС: ожидалось 5 импликант, получено {env2.Steps.Count}");
        int lits = env2.Steps.Sum(s => r.Matrix!.Rows[s.Row].Literals);
        Check(lits == 15, $"ЛЗС: ожидалось 15 букв, получено {lits}");
        var cols = env2.Steps.Select(s => r.Matrix!.Minterms[s.Column]).ToArray();
        Check(cols.SequenceEqual(new[] { 1, 2, 3, 12, 13 }),
            "ЛЗС: последовательность столбцов должна совпадать с таблицей 2.1");
        Console.WriteLine($"  импликант: {env2.Steps.Count}, букв: {lits}, столбцы: {string.Join(",", cols)}, микротактов: {env2.ClocksElapsed}");
        Check(env2.Steps.Count >= 3 && env2.Steps[2].ColumnOnes == 2,
            $"ЛЗС: ColumnOnes шага 3 должен быть 2, получено {(env2.Steps.Count >= 3 ? env2.Steps[2].ColumnOnes : -1)}");
        Check(env2.ClocksElapsed > env2.Steps.Count,
            "ЛЗС: на каждую импликанту должно приходиться несколько микротактов, а не один");
        Check(env2.Steps.All(s => env2.Elements[s.Row, s.Column].Struck),
            "ЛЗС: выбранные единицы должны быть закрыты покрытием");
    }

    /// <summary>Полный перебор подмножеств строк для маленьких матриц.</summary>
    private static (int terms, int literals) BruteForce(CoverMatrix m)
    {
        int n = m.Rows.Count;
        int bestLit = int.MaxValue, bestTerms = int.MaxValue;
        for (long mask = 1; mask < (1L << n); mask++)
        {
            var covered = new BitSet(m.ColumnCount);
            int lit = 0, terms = 0;
            for (int i = 0; i < n; i++)
            {
                if ((mask & (1L << i)) == 0) continue;
                covered.OrInPlace(m.RowMasks[i]);
                lit += m.Rows[i].Literals;
                terms++;
            }
            if (!covered.Equals(m.AllColumns)) continue;
            if (lit < bestLit || (lit == bestLit && terms < bestTerms))
            {
                bestLit = lit;
                bestTerms = terms;
            }
        }
        return (bestTerms, bestLit);
    }

    private static void TestAgainstBruteForce()
    {
        var rng = new Random(7);
        int cases = 0;
        for (int n = 2; n <= 6; n++)
        {
            for (int k = 0; k < 60; k++)
            {
                var minterms = FunctionGenerator.RandomMinterms(n, 0.2 + rng.NextDouble() * 0.6, rng);
                var primes = QuineMcCluskey.PrimeImplicants(n, minterms);
                if (primes.Count == 0 || primes.Count > 18) continue;
                var matrix = new CoverMatrix(n, primes, minterms);
                var exact = ExactCover.Solve(matrix, CoverMode.LiteralsFirst);
                var (bt, bl) = BruteForce(matrix);
                Check(exact.Rows.Count > 0, $"n={n}: решение не найдено");
                Check(exact.Literals == bl, $"n={n}: буквы {exact.Literals} != перебор {bl}");
                Check(exact.Terms == bt, $"n={n}: импликанты {exact.Terms} != перебор {bt}");
                cases++;
            }
        }
        Console.WriteLine($"  проверено случаев: {cases}");
    }

    private static void TestAgainstPetrick()
    {
        var rng = new Random(11);
        int cases = 0;
        for (int n = 3; n <= 6; n++)
        {
            for (int k = 0; k < 40; k++)
            {
                var minterms = FunctionGenerator.RandomMinterms(n, 0.3 + rng.NextDouble() * 0.5, rng);
                var primes = QuineMcCluskey.PrimeImplicants(n, minterms);
                if (primes.Count == 0 || primes.Count > 14) continue;
                var matrix = new CoverMatrix(n, primes, minterms);
                var exact = ExactCover.Solve(matrix, CoverMode.LiteralsFirst);
                var petrick = ExactCover.Petrick(matrix);
                int petrickLit = matrix.TermsLiterals(petrick);
                Check(exact.Literals == petrickLit, $"n={n}: {exact.Literals} != Петрик {petrickLit}");
                cases++;
            }
        }
        Console.WriteLine($"  проверено случаев: {cases}");
    }

    private static void TestEquivalence()
    {
        var rng = new Random(21);
        for (int n = 2; n <= 7; n++)
        {
            for (int k = 0; k < 30; k++)
            {
                var minterms = FunctionGenerator.RandomMinterms(n, 0.15 + rng.NextDouble() * 0.7, rng);
                var result = Minimizer.Run(n, minterms);
                var chosen = result.Exact!.Rows.Select(r => result.Primes[r]).ToList();
                Check(Minimizer.Verify(n, minterms, chosen), $"n={n}: минимальная ДНФ не эквивалентна функции");
                var greedy = result.Greedy!.Rows.Select(r => result.Primes[r]).ToList();
                Check(Minimizer.Verify(n, minterms, greedy), $"n={n}: покрытие ЛЗС не эквивалентно функции");
            }
        }
        Console.WriteLine("  эквивалентность подтверждена");
    }

    private static void TestCounterexample()
    {
        var found = Benchmark.FindGreedyFailure(4, 3000, 5);
        if (found == null)
        {
            Console.WriteLine("  контрпример не найден (увеличьте число попыток)");
            _failures++;
            return;
        }
        var f = found.Value;
        Console.WriteLine($"  n={f.NVars}, наборы: {string.Join(",", f.Minterms)}");
        Console.WriteLine($"  ЛЗС: {f.GreedyTerms} импликант / {f.GreedyLiterals} букв; точный: {f.ExactTerms} / {f.ExactLiterals}");
        Check(f.GreedyLiterals > f.ExactLiterals, "ЛЗС должен быть хуже");
    }

    private static void TestPerformance()
    {
        var configs = new List<BenchConfig>();
        for (int n = 3; n <= 8; n++)
            configs.Add(new BenchConfig { NVars = n, Density = 0.5, Instances = 20 });

        var rows = Benchmark.Run(configs);
        Console.WriteLine("  n | наборов | импликант | Квайн, мкс | ЛЗС, мкс | точный, мкс | ЛЗС хуже, %");
        foreach (var r in rows)
            Console.WriteLine($"  {r.NVars} | {r.AvgMinterms,9:F1} | {r.AvgPrimes,9:F1} | {r.QmUs,10:F1} | {r.GreedyUs,11:F1} | {r.ExactUs,11:F1} | {r.GreedyWorsePercent,14:F1}");
    }
}
