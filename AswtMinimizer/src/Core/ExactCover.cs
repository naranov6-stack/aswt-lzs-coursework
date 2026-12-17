using System.Diagnostics;

namespace Aswt.Core;

/// <summary>Критерий оптимальности минимальной ДНФ.</summary>
public enum CoverMode
{
    /// <summary>Сначала минимизируется число термов (импликант), затем — число букв.</summary>
    TermsFirst,

    /// <summary>Сначала минимизируется число букв, затем — число термов (классическая минимальная ДНФ).</summary>
    LiteralsFirst
}

public sealed class CoverSolution
{
    public List<int> Rows { get; } = new();
    public int Terms => Rows.Count;
    public int Literals { get; set; }
    public long Nodes { get; set; }
    public double Milliseconds { get; set; }

    /// <summary>Доказана ли оптимальность (не сработал ли лимит узлов/времени).</summary>
    public bool Proven { get; set; }

    public override string ToString() => $"{Terms} термов, {Literals} букв";
}

/// <summary>Одно событие трассировки точного поиска для пошаговой визуализации.</summary>
public sealed class ExactEvent
{
    public string Kind { get; init; } = "";
    public long Node { get; init; }
    public int UncoveredCount { get; init; }
    public int LowerBound { get; init; }
    public int BranchColumn { get; init; } = -1;
    public int[] Candidates { get; init; } = Array.Empty<int>();
    public int[] CurrentRows { get; init; } = Array.Empty<int>();
    public int[] BestRows { get; init; } = Array.Empty<int>();
    public int CurrentTerms { get; init; }
    public int CurrentLiterals { get; init; }
    public int BestTerms { get; init; }
    public int BestLiterals { get; init; }
}

/// <summary>
/// Точный поиск минимального покрытия импликантной матрицы.
///
/// Схема решения:
///   1. Выделение ядра — столбцы с единственной покрывающей строкой обязательно входят в решение.
///   2. Отбрасывание доминируемых строк: если строка A покрывает надмножество столбцов строки B
///      и стоит не дороже, то B в оптимальном решении не нужна.
///   3. Поиск в глубину с ветвлением по «самому тесному» столбцу (minimum remaining values)
///      и нижней оценкой по независимым столбцам.
///   4. Начальное решение берётся жадным алгоритмом, что сразу даёт хорошую отсечку.
///   5. Повторно посещённые состояния (маска непокрытых столбцов) отсекаются по memo-таблице.
///
/// В отличие от жадного алгоритма, метод даёт гарантированно минимальную ДНФ,
/// а счётчик узлов и время позволяют оценить вычислительную сложность.
/// </summary>
public static class ExactCover
{
    private sealed class Context
    {
        public required CoverMatrix M;
        public required int[] Cost1;
        public required int[] Cost2;
        public required List<int>[] ColRows;
        public required BitSet[] RowMasks;
        public required bool[] Active;
        public long Nodes;
        public long NodeLimit = 20_000_000;
        public TimeSpan TimeLimit = TimeSpan.FromSeconds(15);
        public Stopwatch Watch = new();
        public bool Aborted;
        public List<int> Best = new();
        public int Best1 = int.MaxValue;
        public int Best2 = int.MaxValue;
        public readonly Dictionary<BitSet, (int First, int Second)> Memo = new();
        public System.Threading.CancellationToken Token;
        public List<ExactEvent>? Trace;
        public int TraceLimit = 600;
    }

    public static CoverSolution Solve(CoverMatrix matrix, CoverMode mode = CoverMode.LiteralsFirst,
        TimeSpan? timeLimit = null, long nodeLimit = 20_000_000,
        System.Threading.CancellationToken token = default, List<ExactEvent>? trace = null)
    {
        var sw = Stopwatch.StartNew();
        var ctx = new Context
        {
            M = matrix,
            Cost1 = new int[matrix.Rows.Count],
            Cost2 = new int[matrix.Rows.Count],
            ColRows = matrix.ColumnRows,
            RowMasks = matrix.RowMasks,
            Active = new bool[matrix.Rows.Count],
            NodeLimit = nodeLimit,
            TimeLimit = timeLimit ?? TimeSpan.FromSeconds(15),
            Token = token,
            Watch = sw,
            Trace = trace
        };

        for (int i = 0; i < matrix.Rows.Count; i++)
        {
            int lit = matrix.Rows[i].Literals;
            if (mode == CoverMode.LiteralsFirst) { ctx.Cost1[i] = lit; ctx.Cost2[i] = 1; }
            else { ctx.Cost1[i] = 1; ctx.Cost2[i] = lit; }
            ctx.Active[i] = true;
        }

        var result = new CoverSolution();

        if (matrix.ColumnCount == 0)
        {
            result.Proven = true;
            result.Milliseconds = sw.Elapsed.TotalMilliseconds;
            return result;
        }

        // начальное приближение — жадный алгоритм
        var greedy = GreedyCover.Solve(matrix);
        if (greedy.Complete)
        {
            ctx.Best = new List<int>(greedy.Rows);
            ctx.Best1 = greedy.Rows.Sum(r => ctx.Cost1[r]);
            ctx.Best2 = greedy.Rows.Sum(r => ctx.Cost2[r]);
        }

        // ядро: столбцы, покрываемые единственной строкой
        var chosen = new List<int>();
        var covered = new BitSet(matrix.ColumnCount);
        bool progress = true;
        while (progress)
        {
            progress = false;
            for (int j = 0; j < matrix.ColumnCount; j++)
            {
                if (covered[j]) continue;
                var rows = ctx.ColRows[j];
                if (rows.Count == 1 && !chosen.Contains(rows[0]))
                {
                    chosen.Add(rows[0]);
                    covered.OrInPlace(ctx.RowMasks[rows[0]]);
                    progress = true;
                }
            }
        }

        var uncovered = matrix.AllColumns.AndNot(covered);
        if (!uncovered.IsEmpty)
        {
            MarkActive(ctx, uncovered);
            RemoveDominatedRows(ctx, uncovered);
            Search(ctx, uncovered, chosen.Sum(r => ctx.Cost1[r]), chosen.Sum(r => ctx.Cost2[r]), chosen);
        }

        if (ctx.Best.Count == 0 && !greedy.Complete)
        {
            result.Proven = false;
            result.Milliseconds = sw.Elapsed.TotalMilliseconds;
            result.Nodes = ctx.Nodes;
            return result;
        }

        result.Rows.AddRange(ctx.Best);
        result.Literals = matrix.TermsLiterals(ctx.Best);
        result.Nodes = ctx.Nodes;
        result.Milliseconds = sw.Elapsed.TotalMilliseconds;
        result.Proven = !ctx.Aborted;
        return result;
    }

    private static void MarkActive(Context ctx, BitSet uncovered)
    {
        for (int i = 0; i < ctx.RowMasks.Length; i++)
            ctx.Active[i] = ctx.RowMasks[i].Intersects(uncovered);
    }

    /// <summary>Отбрасывание доминируемых строк (если A ⊇ B и cost(A) ≤ cost(B), то B не нужна).</summary>
    private static void RemoveDominatedRows(Context ctx, BitSet uncovered)
    {
        int n = ctx.RowMasks.Length;
        for (int b = 0; b < n; b++)
        {
            if (!ctx.Active[b]) continue;
            for (int a = 0; a < n; a++)
            {
                if (a == b || !ctx.Active[a]) continue;
                if (!ctx.RowMasks[b].IsSubsetOf(ctx.RowMasks[a])) continue;
                if (!LessOrEqualCost(ctx, a, b)) continue;
                if (ctx.RowMasks[a].Equals(ctx.RowMasks[b]) && a > b) continue; // оставляем одну из равных
                ctx.Active[b] = false;
                break;
            }
        }
    }

    private static bool LessOrEqualCost(Context ctx, int a, int b)
    {
        if (ctx.Cost1[a] != ctx.Cost1[b]) return ctx.Cost1[a] < ctx.Cost1[b];
        return ctx.Cost2[a] <= ctx.Cost2[b];
    }

    private static void TraceAdd(Context ctx, ExactEvent ev)
    {
        if (ctx.Trace == null || ctx.Trace.Count >= ctx.TraceLimit) return;
        ctx.Trace.Add(ev);
    }

    private static void Search(Context ctx, BitSet uncovered, int cur1, int cur2, List<int> current)
    {
        ctx.Nodes++;
        if (ctx.Token.IsCancellationRequested) { ctx.Aborted = true; return; }
        if (ctx.Nodes > ctx.NodeLimit || ctx.Watch.Elapsed > ctx.TimeLimit)
        {
            ctx.Aborted = true;
            return;
        }

        if (uncovered.IsEmpty)
        {
            if (cur1 < ctx.Best1 || (cur1 == ctx.Best1 && cur2 < ctx.Best2))
            {
                ctx.Best1 = cur1;
                ctx.Best2 = cur2;
                ctx.Best = new List<int>(current);
            }
            TraceAdd(ctx, new ExactEvent
            {
                Kind = "solution", Node = ctx.Nodes, UncoveredCount = 0,
                CurrentTerms = cur1, CurrentLiterals = cur2,
                CurrentRows = current.ToArray(), BestTerms = ctx.Best1, BestLiterals = ctx.Best2,
                BestRows = ctx.Best.ToArray()
            });
            return;
        }

        // уже рассматривали это состояние с не худшей стоимостью
        if (ctx.Memo.TryGetValue(uncovered, out var seen) &&
            (seen.First < cur1 || (seen.First == cur1 && seen.Second <= cur2)))
        {
            TraceAdd(ctx, new ExactEvent
            {
                Kind = "memo", Node = ctx.Nodes, UncoveredCount = uncovered.Count,
                CurrentTerms = cur1, CurrentLiterals = cur2, CurrentRows = current.ToArray(),
                BestTerms = ctx.Best1, BestLiterals = ctx.Best2, BestRows = ctx.Best.ToArray()
            });
            return;
        }
        if (ctx.Memo.Count > 400_000) ctx.Memo.Clear();
        ctx.Memo[uncovered] = (cur1, cur2);

        int lb = LowerBound(ctx, uncovered);
        if (cur1 + lb > ctx.Best1 || (cur1 + lb == ctx.Best1 && cur2 >= ctx.Best2))
        {
            TraceAdd(ctx, new ExactEvent
            {
                Kind = "prune", Node = ctx.Nodes, UncoveredCount = uncovered.Count, LowerBound = lb,
                CurrentTerms = cur1, CurrentLiterals = cur2, CurrentRows = current.ToArray(),
                BestTerms = ctx.Best1, BestLiterals = ctx.Best2, BestRows = ctx.Best.ToArray()
            });
            return;
        }

        // ветвление по столбцу с наименьшим числом покрывающих строк
        int branchCol = -1;
        int minOptions = int.MaxValue;
        foreach (int j in uncovered.Indices())
        {
            int options = 0;
            foreach (int r in ctx.ColRows[j])
                if (ctx.Active[r] && ctx.RowMasks[r].Intersects(uncovered)) options++;
            if (options == 0) return;
            if (options < minOptions)
            {
                minOptions = options;
                branchCol = j;
                if (options == 1) break;
            }
        }
        if (branchCol < 0) return;

        var candidates = new List<int>();
        foreach (int r in ctx.ColRows[branchCol])
            if (ctx.Active[r] && ctx.RowMasks[r].Intersects(uncovered)) candidates.Add(r);

        // сначала строки с наибольшим покрытием и наименьшей стоимостью
        candidates.Sort((a, b) =>
        {
            int ca = ctx.Cost1[a], cb = ctx.Cost1[b];
            if (ca != cb) return ca.CompareTo(cb);
            int na = ctx.RowMasks[a].AndWith(uncovered).Count;
            int nb = ctx.RowMasks[b].AndWith(uncovered).Count;
            if (na != nb) return nb.CompareTo(na);
            return a.CompareTo(b);
        });

        TraceAdd(ctx, new ExactEvent
        {
            Kind = "branch", Node = ctx.Nodes, UncoveredCount = uncovered.Count, LowerBound = lb,
            BranchColumn = branchCol, Candidates = candidates.ToArray(), CurrentTerms = cur1, CurrentLiterals = cur2,
            CurrentRows = current.ToArray(), BestTerms = ctx.Best1, BestLiterals = ctx.Best2, BestRows = ctx.Best.ToArray()
        });

        foreach (int r in candidates)
        {
            var next = uncovered.AndNot(ctx.RowMasks[r]);
            current.Add(r);
            Search(ctx, next, cur1 + ctx.Cost1[r], cur2 + ctx.Cost2[r], current);
            current.RemoveAt(current.Count - 1);
            if (ctx.Aborted) return;
        }
    }

    /// <summary>
    /// Нижняя оценка стоимости покрытия оставшихся столбцов.
    /// Строится по максимальному множеству «независимых» столбцов: никакая строка
    /// не покрывает два столбца из этого множества, поэтому каждому из них нужна
    /// отдельная импликанта. Оценка корректна (не превышает оптимум).
    /// </summary>
    private static int LowerBound(Context ctx, BitSet uncovered)
    {
        int lb = 0;
        var rest = new BitSet(uncovered);
        while (!rest.IsEmpty)
        {
            int col = rest.FirstIndex();
            int minCost = int.MaxValue;
            foreach (int r in ctx.ColRows[col])
                if (ctx.Active[r] && ctx.RowMasks[r].Intersects(uncovered))
                    minCost = Math.Min(minCost, ctx.Cost1[r]);
            if (minCost == int.MaxValue) return int.MaxValue / 2;
            lb += minCost;
            rest.Clear(col);
            foreach (int r in ctx.ColRows[col]) rest.AndNotInPlace(ctx.RowMasks[r]);
        }
        return lb;
    }

    /// <summary>
    /// Эталонный метод Петрика для небольших матриц: строит произведение сумм
    /// и выбирает минимальный по стоимости вариант. Используется в тестах
    /// для независимой проверки ветвей и границ.
    /// </summary>
    public static List<int> Petrick(CoverMatrix matrix, int maxTerms = 200_000)
    {
        var products = new List<BitSet> { new(matrix.Rows.Count) };
        for (int j = 0; j < matrix.ColumnCount; j++)
        {
            var columnSet = new BitSet(matrix.Rows.Count);
            foreach (int r in matrix.ColumnRows[j]) columnSet.Set(r);
            if (columnSet.IsEmpty) continue;

            var next = new List<BitSet>(products.Count * 2);
            foreach (var p in products)
            {
                foreach (int r in columnSet.Indices())
                {
                    var q = new BitSet(p);
                    q.Set(r);
                    next.Add(q);
                }
            }

            // поглощение: если A ⊆ B, вариант B не нужен
            next.Sort((a, b) => a.Count.CompareTo(b.Count));
            var kept = new List<BitSet>();
            foreach (var q in next)
            {
                bool dominated = false;
                foreach (var k in kept)
                {
                    if (k.IsSubsetOf(q)) { dominated = true; break; }
                }
                if (!dominated) kept.Add(q);
            }
            products = kept;
            if (products.Count > maxTerms) break;
        }

        int bestCost = int.MaxValue;
        BitSet? best = null;
        foreach (var p in products)
        {
            int cost = 0;
            foreach (int r in p.Indices()) cost += matrix.Rows[r].Literals;
            if (cost < bestCost) { bestCost = cost; best = p; }
        }
        var rows = best?.Indices().ToList() ?? new List<int>();
        rows.Sort();
        return rows;
    }
}
