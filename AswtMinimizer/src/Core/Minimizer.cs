using System.Diagnostics;
using System.Text;

namespace Aswt.Core;

/// <summary>Полный результат минимизации: все промежуточные структуры и формулы.</summary>
public sealed class MinimizationResult
{
    public int NVars { get; init; }
    public IReadOnlyList<int> Minterms { get; init; } = Array.Empty<int>();
    public IReadOnlyList<Implicant> Primes { get; init; } = Array.Empty<Implicant>();
    public CoverMatrix? Matrix { get; init; }
    public GreedyResult? Greedy { get; init; }
    public CoverSolution? Exact { get; init; }
    public double QmMs { get; set; }
    public double ExactMs => Exact?.Milliseconds ?? 0;

    /// <summary>Время жадного поиска, мс (для отображения в быстром режиме).</summary>
    public double GreedyMs { get; set; }

    public string OnSetFormula { get; set; } = "";
    public string PrimeFormula { get; set; } = "";
    public string MinimalFormula { get; set; } = "";
    public string GreedyFormula { get; set; } = "";

    /// <summary>Выигрыш точного алгоритма над жадным в буквах.</summary>
    public int LiteralGain => (Greedy?.Literals ?? 0) - (Exact?.Literals ?? 0);

    public int TermGain => (Greedy?.Terms ?? 0) - (Exact?.Terms ?? 0);
}

/// <summary>Фасад над алгоритмами: одна точка входа для интерфейса и тестов.</summary>
public static class Minimizer
{
    public static MinimizationResult Run(int nVars, IReadOnlyCollection<int> minterms,
        CoverMode mode = CoverMode.LiteralsFirst, bool withGreedy = true, bool withExact = true,
        System.Threading.CancellationToken token = default)
    {
        if (nVars is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(nVars));
        int universe = 1 << nVars;
        var ordered = minterms.Where(m => m >= 0 && m < universe).Distinct().OrderBy(m => m).ToList();
        if (ordered.Count == 0) throw new ArgumentException("Множество единичных наборов пусто", nameof(minterms));

        var swQm = Stopwatch.StartNew();
        var primes = QuineMcCluskey.PrimeImplicants(nVars, ordered);
        swQm.Stop();

        var matrix = new CoverMatrix(nVars, primes, ordered);
        // быстрый режим: точный перебор не выполняется, ответом служит жадное покрытие
        var swGreedy = Stopwatch.StartNew();
        var greedy = withGreedy ? GreedyCover.Solve(matrix) : null;
        swGreedy.Stop();
        var exact = withExact ? ExactCover.Solve(matrix, mode, token: token) : null;

        var result = new MinimizationResult
        {
            NVars = nVars,
            Minterms = ordered,
            Primes = primes,
            Matrix = matrix,
            Greedy = greedy,
            Exact = exact,
            GreedyMs = greedy != null ? swGreedy.Elapsed.TotalMilliseconds : 0,
            QmMs = swQm.Elapsed.TotalMilliseconds
        };

        result.OnSetFormula = BuildDnf(nVars, ordered.Select(m => (m, (1 << nVars) - 1)));
        result.PrimeFormula = JoinConjunctions(nVars, primes);
        if (exact != null)
            result.MinimalFormula = JoinConjunctions(nVars, exact.Rows.Select(r => primes[r]));
        else if (greedy != null)
            result.MinimalFormula = JoinConjunctions(nVars, greedy.Rows.Select(r => primes[r]));
        if (greedy != null) result.GreedyFormula = JoinConjunctions(nVars, greedy.Rows.Select(r => primes[r]));
        return result;
    }

    public static string JoinConjunctions(int nVars, IEnumerable<Implicant> implicants)
    {
        var list = implicants.ToList();
        if (list.Count == 0) return "0";
        return string.Join(" ∨ ", list.Select(i => i.ToConjunction(nVars)));
    }

    /// <summary>СДНФ по списку наборов (для отображения исходной функции).</summary>
    public static string BuildDnf(int nVars, IEnumerable<(int minterm, int mask)> terms)
    {
        var sb = new StringBuilder();
        foreach (var (m, _) in terms)
        {
            if (sb.Length > 0) sb.Append(" ∨ ");
            if (nVars == 0) { sb.Append('1'); continue; }
            for (int i = 0; i < nVars; i++)
            {
                if (i > 0) sb.Append('·');
                if ((m & (1 << i)) == 0) sb.Append('¬');
                sb.Append('x');
                sb.Append(Implicant.SubscriptDigit(i + 1));
            }
        }
        return sb.Length == 0 ? "0" : sb.ToString();
    }

    /// <summary>Проверка эквивалентности полученной ДНФ исходному множеству наборов.</summary>
    public static bool Verify(int nVars, IReadOnlyCollection<int> minterms, IEnumerable<Implicant> dnf)
    {
        var onSet = new HashSet<int>(minterms);
        var terms = dnf.ToList();
        for (int m = 0; m < (1 << nVars); m++)
        {
            bool covered = terms.Any(t => t.Covers[m]);
            bool expected = onSet.Contains(m);
            if (covered != expected) return false;
        }
        return true;
    }
}
