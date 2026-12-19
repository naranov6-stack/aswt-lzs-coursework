using System.Text;

namespace Aswt.Core;

/// <summary>Состояние элемента ЛЗС: значение матрицы и триггеры двух слоёв.</summary>
public sealed class LzsElement
{
    public LzsElement(int row, int col, bool bit)
    {
        Row = row;
        Col = col;
        Bit = bit;
    }

    public int Row { get; }
    public int Col { get; }
    public bool Bit { get; }

    /// <summary>Верхний слой Cв: 0 — A, 1 — B (единица вычеркнута при поиске столбца).</summary>
    public int UpperTrigger { get; internal set; }

    /// <summary>Нижний слой Cн: 0 — A, 1 — B (нуль вычеркнут при поиске строки).</summary>
    public int LowerTrigger { get; internal set; }

    /// <summary>Элемент закрыт выбранной импликантой.</summary>
    public bool Struck { get; internal set; }

    /// <summary>Был вычеркнут на последнем микротакте (для подсветки).</summary>
    public bool JustCrossed { get; internal set; }

    /// <summary>Был закрыт выбранной строкой на последнем шаге.</summary>
    public bool JustStruck { get; internal set; }

    public bool InSelectedColumn { get; internal set; }
    public bool InSelectedRow { get; internal set; }

    /// <summary>Сигнал на вертикальном выходе элемента: 1 появляется только после вычеркивания единицы.</summary>
    public int VerticalOutput => Bit && (UpperTrigger == 1 || Struck) ? 1 : 0;
}

/// <summary>Кандидат строки: номер строки и число покрываемых ею единиц.</summary>
public readonly record struct LzsCandidate(int Row, int Cover);

/// <summary>Одна законченная импликанта (шаг алгоритма ЛЗС).</summary>
public sealed class LzsStep
{
    public int Index { get; init; }
    public int Column { get; init; }
    public int ColumnOnes { get; init; }
    public IReadOnlyList<LzsCandidate> Candidates { get; init; } = Array.Empty<LzsCandidate>();
    public int Row { get; init; }
    public int Struck { get; init; }
    public int Remaining { get; init; }
    public string Implicant { get; init; } = "";
    public string ColumnLabel { get; init; } = "";
}

public enum LzsPhase
{
    /// <summary>Поиск столбца с минимальным числом единиц.</summary>
    ColumnSearch,
    /// <summary>Поиск строки среди строк, отмеченных маской MY.</summary>
    RowSearch,
    /// <summary>Импликанта внесена в решение; нужен следующий микротакт для нового цикла.</summary>
    CycleComplete,
    /// <summary>Все столбцы покрыты.</summary>
    Complete
}

/// <summary>
/// Потакто-микротактная модель операционной логико-запоминающей среды (занятие 2).
///
/// Один вызов <see cref="Step"/> — один такт синхросигнала:
/// * в фазе поиска столбца в каждом незамаскированном столбце вычёркивается по одной единице;
/// * нижнее обрамление срабатывает у столбца, в котором единицы кончились первыми;
/// * левый из таких столбцов фиксируется и по нему формируется маска MY;
/// * в фазе поиска строки в каждой строке из MY вычёркивается по одному нулю;
/// * правое обрамление срабатывает у строки, в которой нули кончились первыми;
/// * верхний из таких строк фиксируется, её единицы закрывают столбцы, маска MX обновляется.
///
/// Модель намеренно не подменяет процесс мгновенным выбором «лучшего» столбца или строки:
/// без последовательности тактов и работы обрамления индикация ЛЗС не имела бы смысла.
/// </summary>
public sealed class LzsEnvironment
{
    private readonly CoverMatrix _matrix;
    private readonly bool[,] _struck;
    private readonly bool[] _columnClosed;
    private readonly bool[] _rowUsed;
    private HashSet<int>? _exactRows;
    private readonly List<LzsStep> _steps = new();
    private readonly List<(int Row, int Col)> _lastCrossedOnes = new();
    private readonly List<(int Row, int Col)> _lastCrossedZeros = new();
    private int[] _cycleColumnOnes = Array.Empty<int>();

    public LzsEnvironment(CoverMatrix matrix)
    {
        _matrix = matrix;
        int rows = matrix.Rows.Count;
        int cols = matrix.ColumnCount;
        Elements = new LzsElement[rows, cols];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
                Elements[r, c] = new LzsElement(r, c, matrix.RowMasks[r][c]);

        _struck = new bool[rows, cols];
        _columnClosed = new bool[cols];
        _rowUsed = new bool[rows];
        ColumnMask = new bool[cols];
        RowMask = new bool[rows];
        ColumnExtra = new bool[cols];
        RowExtra = new bool[rows];
        _cycleColumnOnes = new int[cols];
        Reset();
    }

    public CoverMatrix Matrix => _matrix;
    public int Rows => _matrix.Rows.Count;
    public int Columns => _matrix.ColumnCount;
    public LzsElement[,] Elements { get; }
    public IReadOnlyList<LzsStep> Steps => _steps;

    /// <summary>Горизонтальная маска MX: true — столбец ещё участвует в поиске.</summary>
    public bool[] ColumnMask { get; }
    /// <summary>Вертикальная маска MY: true — строка входит в выбранные строки.</summary>
    public bool[] RowMask { get; }

    /// <summary>Нижние дополнительные элементы: столбец сработал (единицы кончились).</summary>
    public bool[] ColumnExtra { get; }
    /// <summary>Правые дополнительные элементы: строка сработала (нули кончились).</summary>
    public bool[] RowExtra { get; }

    public LzsPhase Phase { get; private set; }
    /// <summary>Номер такта внутри текущей фазы (после перехода фазы обнуляется).</summary>
    public int PhaseClock { get; private set; }
    /// <summary>Всего микротактов выполнено с момента сброса.</summary>
    public int ClocksElapsed { get; private set; }

    public int SelectedColumn { get; private set; } = -1;
    public int SelectedRow { get; private set; } = -1;
    public bool ColumnRegistered => SelectedColumn >= 0;
    public int UncoveredCount { get; private set; }
    public bool IsComplete => UncoveredCount == 0;
    public IReadOnlyList<LzsCandidate> Candidates { get; private set; } = Array.Empty<LzsCandidate>();
    public IReadOnlyList<(int Row, int Col)> LastCrossedOnes => _lastCrossedOnes;
    public IReadOnlyList<(int Row, int Col)> LastCrossedZeros => _lastCrossedZeros;

    public IReadOnlyCollection<int>? ExactRows => _exactRows;
    public int CycleColumnOnes(int col) => col >= 0 && col < _cycleColumnOnes.Length ? _cycleColumnOnes[col] : 0;

    /// <summary>Ограничить работу среды строками заранее найденного покрытия (служебный режим).</summary>
    public void SetExactRows(IEnumerable<int> rows)
    {
        _exactRows = new HashSet<int>(rows);
        Reset();
    }

    public void Reset()
    {
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Columns; c++)
            {
                _struck[r, c] = false;
                Elements[r, c].UpperTrigger = 0;
                Elements[r, c].LowerTrigger = 0;
                Elements[r, c].Struck = false;
                Elements[r, c].JustCrossed = false;
                Elements[r, c].JustStruck = false;
                Elements[r, c].InSelectedColumn = false;
                Elements[r, c].InSelectedRow = false;
            }
        for (int c = 0; c < Columns; c++)
        {
            _columnClosed[c] = false;
            ColumnMask[c] = true;
            ColumnExtra[c] = false;
        }
        for (int r = 0; r < Rows; r++)
        {
            _rowUsed[r] = false;
            RowMask[r] = IsRowAvailable(r);
            RowExtra[r] = false;
        }
        SelectedColumn = -1;
        SelectedRow = -1;
        Candidates = Array.Empty<LzsCandidate>();
        _steps.Clear();
        _lastCrossedOnes.Clear();
        _lastCrossedZeros.Clear();
        UncoveredCount = Columns;
        ClocksElapsed = 0;
        PhaseClock = 0;
        BeginCycle();
    }

    /// <summary>Начать новый цикл поиска импликанты: слои возвращаются в A, маски MY заново открыты.</summary>
    private void BeginCycle()
    {
        foreach (var el in Elements)
        {
            el.UpperTrigger = 0;
            el.LowerTrigger = 0;
            el.JustCrossed = false;
            el.JustStruck = false;
            el.InSelectedColumn = false;
            el.InSelectedRow = false;
        }
        SelectedColumn = -1;
        SelectedRow = -1;
        Candidates = Array.Empty<LzsCandidate>();
        _lastCrossedOnes.Clear();
        _lastCrossedZeros.Clear();
        PhaseClock = 0;
        for (int r = 0; r < Rows; r++)
        {
            RowMask[r] = IsRowAvailable(r);
            RowExtra[r] = false;
        }
        for (int c = 0; c < Columns; c++) ColumnExtra[c] = false;
        _cycleColumnOnes = new int[Columns];
        for (int c = 0; c < Columns; c++)
            _cycleColumnOnes[c] = ColumnMask[c] ? CountAliveOnes(c) : 0;
        Phase = LzsPhase.ColumnSearch;
    }

    /// <summary>Один такт синхросигнала: шаг текущей фазы.</summary>
    public bool Step()
    {
        if (IsComplete) return false;
        if (Phase == LzsPhase.CycleComplete)
        {
            BeginCycle();
            return AdvanceColumnSearch();
        }
        if (Phase == LzsPhase.ColumnSearch) return AdvanceColumnSearch();
        if (Phase == LzsPhase.RowSearch) return AdvanceRowSearch();
        return false;
    }

    /// <summary>Поиск столбца: вычеркнуть по одной единице в каждом активном столбце.</summary>
    private bool AdvanceColumnSearch()
    {
        ClearCrossMarks();
        for (int c = 0; c < Columns; c++)
        {
            if (!ColumnMask[c]) continue;
            int r = FindTopmostUncrossedOne(c);
            if (r >= 0)
            {
                Elements[r, c].UpperTrigger = 1;
                Elements[r, c].JustCrossed = true;
                _lastCrossedOnes.Add((r, c));
            }
            if (RemainingColumnOnes(c) == 0) ColumnExtra[c] = true;
        }
        PhaseClock++;
        ClocksElapsed++;

        int chosen = -1;
        for (int c = 0; c < Columns; c++)
        {
            if (!ColumnMask[c]) continue;
            if (RemainingColumnOnes(c) != 0) continue;
            ColumnExtra[c] = true;
            chosen = c; // приоритет — первый слева
            break;
        }
        if (chosen >= 0)
            RegisterColumn(chosen);
        return true;
    }

    /// <summary>Выбор строки: вычеркнуть по одному нулю в каждой строке из MY.</summary>
    private bool AdvanceRowSearch()
    {
        ClearCrossMarks();
        for (int r = 0; r < Rows; r++)
        {
            if (!RowMask[r]) continue;
            int c = FindLeftmostUncrossedZero(r);
            if (c >= 0)
            {
                Elements[r, c].LowerTrigger = 1;
                Elements[r, c].JustCrossed = true;
                _lastCrossedZeros.Add((r, c));
            }
            if (RemainingRowZeros(r) == 0) RowExtra[r] = true;
        }
        PhaseClock++;
        ClocksElapsed++;

        int chosen = -1;
        for (int r = 0; r < Rows; r++)
        {
            if (!RowMask[r]) continue;
            if (RemainingRowZeros(r) != 0) continue;
            RowExtra[r] = true;
            chosen = r; // приоритет — первый сверху
            break;
        }
        if (chosen >= 0)
            CommitRow(chosen);
        return true;
    }

    private void RegisterColumn(int col)
    {
        SelectedColumn = col;
        for (int r = 0; r < Rows; r++)
        {
            Elements[r, col].InSelectedColumn = true;
            bool candidate = IsRowAvailable(r) && Elements[r, col].Bit;
            RowMask[r] = candidate;
        }

        var list = new List<LzsCandidate>();
        for (int r = 0; r < Rows; r++)
        {
            if (!RowMask[r]) continue;
            list.Add(new LzsCandidate(r, RowCover(r)));
        }
        list.Sort((a, b) => b.Cover != a.Cover ? b.Cover.CompareTo(a.Cover) : a.Row.CompareTo(b.Row));
        Candidates = list;
        Phase = LzsPhase.RowSearch;
        PhaseClock = 0;
    }

    private void CommitRow(int row)
    {
        SelectedRow = row;
        for (int c = 0; c < Columns; c++)
            Elements[row, c].InSelectedRow = true;

        int struck = 0;
        for (int c = 0; c < Columns; c++)
        {
            if (!ColumnMask[c] || !Elements[row, c].Bit) continue;
            _struck[row, c] = true;
            _columnClosed[c] = true;
            ColumnMask[c] = false;
            Elements[row, c].Struck = true;
            Elements[row, c].UpperTrigger = 1;
            Elements[row, c].JustStruck = true;
            struck++;
        }
        _rowUsed[row] = true;
        // Конец цикла: набор строк по выбранному столбцу больше не действует.
        for (int r = 0; r < Rows; r++) RowMask[r] = false;
        UncoveredCount = 0;
        for (int c = 0; c < Columns; c++)
            if (ColumnMask[c]) UncoveredCount++;

        var implicant = _matrix.Rows[row];
        _steps.Add(new LzsStep
        {
            Index = _steps.Count + 1,
            Column = SelectedColumn,
            ColumnOnes = CycleColumnOnes(SelectedColumn),
            Candidates = Candidates.ToArray(),
            Row = row,
            Struck = struck,
            Remaining = UncoveredCount,
            Implicant = implicant.ToConjunction(_matrix.NVars),
            ColumnLabel = _matrix.Minterms[SelectedColumn].ToString()
        });

        Phase = IsComplete ? LzsPhase.Complete : LzsPhase.CycleComplete;
    }

    /// <summary>Полный проход до исчерпания столбцов (для тестов и служебных снимков).</summary>
    public void RunAll()
    {
        int guard = 0;
        int limit = Math.Max(1000, Rows * Columns * 6 + 100);
        while (!IsComplete && guard++ < limit)
            if (!Step()) break;
    }

    private void ClearCrossMarks()
    {
        foreach (var el in Elements)
        {
            el.JustCrossed = false;
            el.JustStruck = false;
        }
        _lastCrossedOnes.Clear();
        _lastCrossedZeros.Clear();
    }

    private bool IsRowAvailable(int row) =>
        !_rowUsed[row] && (_exactRows == null || _exactRows.Contains(row));

    private int FindTopmostUncrossedOne(int col)
    {
        for (int r = 0; r < Rows; r++)
            if (IsRowAvailable(r) && Elements[r, col].Bit && !_struck[r, col] &&
                Elements[r, col].UpperTrigger == 0)
                return r;
        return -1;
    }

    private int FindLeftmostUncrossedZero(int row)
    {
        for (int c = 0; c < Columns; c++)
            if (ColumnMask[c] && !Elements[row, c].Bit && Elements[row, c].LowerTrigger == 0)
                return c;
        return -1;
    }

    private int CountAliveOnes(int col)
    {
        int n = 0;
        for (int r = 0; r < Rows; r++)
            if (IsRowAvailable(r) && Elements[r, col].Bit && !_struck[r, col])
                n++;
        return n;
    }

    /// <summary>Число живых единиц в столбце (без учёта текущих вычёркиваний в слое).</summary>
    public int ColumnOnes(int col)
    {
        if (col < 0 || col >= Columns || !ColumnMask[col]) return 0;
        return CountAliveOnes(col);
    }

    /// <summary>Сколько единиц в столбце ещё не вычеркнуто верхним слоем.</summary>
    public int RemainingColumnOnes(int col)
    {
        if (col < 0 || col >= Columns || !ColumnMask[col]) return 0;
        int n = 0;
        for (int r = 0; r < Rows; r++)
            if (IsRowAvailable(r) && Elements[r, col].Bit && !_struck[r, col] && Elements[r, col].UpperTrigger == 0)
                n++;
        return n;
    }

    /// <summary>Число живых единиц, которые покрывает строка.</summary>
    public int RowCover(int row)
    {
        int n = 0;
        for (int c = 0; c < Columns; c++)
            if (ColumnMask[c] && Elements[row, c].Bit && !_struck[row, c]) n++;
        return n;
    }

    /// <summary>Сколько нулей в строке ещё не вычеркнуто нижним слоем.</summary>
    public int RemainingRowZeros(int row)
    {
        int n = 0;
        for (int c = 0; c < Columns; c++)
            if (ColumnMask[c] && !Elements[row, c].Bit && Elements[row, c].LowerTrigger == 0) n++;
        return n;
    }

    /// <summary>Единица ещё не закрыта выбранной импликантой (для проверок).</summary>
    public bool IsAlive(int row, int col) =>
        row >= 0 && row < Rows && col >= 0 && col < Columns &&
        Elements[row, col].Bit && !_struck[row, col] && !_columnClosed[col];

    /// <summary>Формула ДНФ по выбранным строкам.</summary>
    public string BuildFormula()
    {
        if (_steps.Count == 0) return "0";
        var sb = new StringBuilder();
        foreach (var s in _steps)
        {
            if (sb.Length > 0) sb.Append(" ∨ ");
            sb.Append(_matrix.Rows[s.Row].ToConjunction(_matrix.NVars));
        }
        return sb.ToString();
    }
}
