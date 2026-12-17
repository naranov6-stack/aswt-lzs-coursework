using System.Text;

namespace Aswt.Core;

/// <summary>Состояние элемента ЛЗС: хранимый бит, триггер и признаки выбора.</summary>
public sealed class LzsElement
{
    public LzsElement(int row, int col, bool bit)
    {
        Row = row;
        Col = col;
        Bit = bit;
        Trigger = bit ? 1 : 0;
    }

    public int Row { get; }
    public int Col { get; }
    public bool Bit { get; }
    /// <summary>Внутреннее состояние триггера: 1 — единица ещё не вычеркнута, 0 — вычеркнута.</summary>
    public int Trigger { get; internal set; }
    public int PreviousTrigger { get; internal set; }
    /// <summary>Состояние триггера верхнего слоя (Cв): 0 — A, 1 — B.</summary>
    public int UpperTrigger { get; internal set; }
    /// <summary>Состояние триггера нижнего слоя (Cн): 0 — A, 1 — B.</summary>
    public int LowerTrigger { get; internal set; }
    public bool Struck { get; internal set; }
    public bool InSelectedColumn { get; internal set; }
    public bool InSelectedRow { get; internal set; }
    public bool JustStruck { get; internal set; }
}

/// <summary>Кандидат такта: строка и число ещё не покрытых единиц, которые она накрывает.</summary>
public readonly record struct LzsCandidate(int Row, int Cover);

/// <summary>Один такт среды: выбранный столбец, кандидаты, выбранная строка, вычеркнутые единицы.</summary>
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

/// <summary>
/// Модель операционной логико-запоминающей среды для задачи поиска минимального покрытия
/// импликантной матрицы (занятие 2 практикума).
///
/// Среда хранит матрицу элементов (строка — импликанта, столбец — единичный набор) и
/// обрамление: маску столбцов MX, маску строк MY, дополнительные элементы строк и столбцов.
/// Такт среды: среди незамаскированных столбцов выбирается столбец с минимальным числом
/// единиц, среди покрывающих его строк — строка с максимальным числом ещё не вычеркнутых
/// единиц; выбранные единицы вычеркиваются, строка вносится в решение.
///
/// Дополнительно среда поддерживает ручной режим: пользователь сам выбирает столбец и
/// строку, а среда проверяет допустимость выбора и фиксирует такт в трассировке.
/// </summary>
public sealed class LzsEnvironment
{
    private readonly CoverMatrix _matrix;
    private readonly bool[,] _struck;
    private readonly bool[] _columnClosed;
    private readonly bool[] _rowUsed;
    private HashSet<int>? _exactRows;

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
        Reset();
    }

    public CoverMatrix Matrix => _matrix;
    public int Rows => _matrix.Rows.Count;
    public int Columns => _matrix.ColumnCount;
    public LzsElement[,] Elements { get; }
    public IReadOnlyList<LzsStep> Steps => _steps;
    private readonly List<LzsStep> _steps = new();

    /// <summary>Горизонтальная маска MX: true — столбец ещё не закрыт.</summary>
    public bool[] ColumnMask { get; }
    /// <summary>Вертикальная маска MY: true — строка может участвовать в такте.</summary>
    public bool[] RowMask { get; }

    /// <summary>Ограничить кандидатов строками заранее найденного минимального покрытия.</summary>
    public void SetExactRows(IEnumerable<int> rows)
    {
        _exactRows = new HashSet<int>(rows);
        Reset();
    }

    public int SelectedColumn { get; private set; } = -1;
    public int SelectedRow { get; private set; } = -1;
    public int UncoveredCount { get; private set; }
    public bool IsComplete => UncoveredCount == 0;
    public IReadOnlyList<LzsCandidate> Candidates { get; private set; } = Array.Empty<LzsCandidate>();

    public void Reset()
    {
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Columns; c++)
            {
                _struck[r, c] = false;
                Elements[r, c].Struck = false;
                Elements[r, c].Trigger = Elements[r, c].Bit ? 1 : 0;
                Elements[r, c].PreviousTrigger = Elements[r, c].Trigger;
                Elements[r, c].UpperTrigger = 0;
                Elements[r, c].LowerTrigger = 0;
                Elements[r, c].InSelectedColumn = false;
                Elements[r, c].InSelectedRow = false;
                Elements[r, c].JustStruck = false;
            }
        for (int c = 0; c < Columns; c++) _columnClosed[c] = false;
        for (int r = 0; r < Rows; r++) _rowUsed[r] = false;
        for (int c = 0; c < Columns; c++) ColumnMask[c] = true;
        for (int r = 0; r < Rows; r++) RowMask[r] = _exactRows == null || _exactRows.Contains(r);
        SelectedColumn = -1;
        SelectedRow = -1;
        Candidates = Array.Empty<LzsCandidate>();
        _steps.Clear();
        UncoveredCount = _matrix.ColumnCount;
    }

    /// <summary>Единица ещё не вычеркнута и столбец не закрыт.</summary>
    public bool IsAlive(int row, int col) => Elements[row, col].Bit && !_struck[row, col] && !_columnClosed[col];

    /// <summary>Число ещё не вычеркнутых единиц в столбце.</summary>
    public int ColumnOnes(int col)
    {
        int n = 0;
        for (int r = 0; r < Rows; r++) if (IsAlive(r, col)) n++;
        return n;
    }

    /// <summary>Число ещё не вычеркнутых единиц, которые накрывает строка.</summary>
    public int RowCover(int row)
    {
        int n = 0;
        for (int c = 0; c < Columns; c++) if (IsAlive(row, c)) n++;
        return n;
    }

    /// <summary>Выбор столбца: допустим любой незакрытый столбец с живыми единицами.</summary>
    public bool SelectColumn(int col)
    {
        if (col < 0 || col >= Columns || _columnClosed[col] || ColumnOnes(col) == 0) return false;
        ClearSelection();
        SelectedColumn = col;
        for (int r = 0; r < Rows; r++)
        {
            Elements[r, col].InSelectedColumn = true;
            // MY := X(a): в маске остаются только строки с единицей в выбранном столбце
            RowMask[r] = (_exactRows == null || _exactRows.Contains(r)) && Elements[r, col].Bit && !_struck[r, col];
        }

        for (int r = 0; r < Rows; r++)
            if (Elements[r, col].Bit && !_struck[r, col]) Elements[r, col].UpperTrigger = 1;

        var list = new List<LzsCandidate>();
        for (int r = 0; r < Rows; r++)
        {
            if (!RowMask[r]) continue;
            if (!Elements[r, col].Bit || _struck[r, col]) continue;
            int cover = 0;
            for (int c = 0; c < Columns; c++) if (IsAlive(r, c)) cover++;
            list.Add(new LzsCandidate(r, cover));
        }
        list.Sort((a, b) => b.Cover != a.Cover ? b.Cover.CompareTo(a.Cover) : a.Row.CompareTo(b.Row));
        Candidates = list;
        return true;
    }

    /// <summary>Выбор строки среди кандидатов выбранного столбца.</summary>
    public bool SelectRow(int row)
    {
        if (SelectedColumn < 0) return false;
        if (!Candidates.Any(x => x.Row == row)) return false;
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Columns; c++)
                Elements[r, c].InSelectedRow = false;
        SelectedRow = row;
        for (int c = 0; c < Columns; c++)
        {
            Elements[row, c].InSelectedRow = true;
            if (Elements[row, c].Bit && !_struck[row, c]) Elements[row, c].LowerTrigger = 1;
        }
        return true;
    }

    /// <summary>Автоматический выбор по правилам среды: самый «тесный» столбец, затем самая покрывающая строка.</summary>
    public bool SelectByRules()
    {
        int best = -1;
        int bestOnes = int.MaxValue;
        for (int c = 0; c < Columns; c++)
        {
            if (_columnClosed[c]) continue;
            int ones = ColumnOnes(c);
            if (ones == 0 || ones >= bestOnes) continue;
            bestOnes = ones;
            best = c;
        }
        if (best < 0) return false;
        if (!SelectColumn(best)) return false;
        return SelectRow(Candidates[0].Row);
    }

    /// <summary>Зафиксировать такт: вычеркнуть единицы выбранной строки и записать трассировку.</summary>
    public LzsStep? Commit()
    {
        if (SelectedColumn < 0 || SelectedRow < 0) return null;

        foreach (var e in Elements) e.JustStruck = false;
        int columnOnesBefore = ColumnOnes(SelectedColumn);

        int struck = 0;
        for (int c = 0; c < Columns; c++)
        {
            if (!IsAlive(SelectedRow, c)) continue;
            _struck[SelectedRow, c] = true;
            _columnClosed[c] = true;
            ColumnMask[c] = false;
            Elements[SelectedRow, c].Struck = true;
            Elements[SelectedRow, c].PreviousTrigger = Elements[SelectedRow, c].Trigger;
            Elements[SelectedRow, c].Trigger = 0;
            Elements[SelectedRow, c].UpperTrigger = 1;
            Elements[SelectedRow, c].LowerTrigger = 1;
            Elements[SelectedRow, c].JustStruck = true;
            struck++;
        }
        _rowUsed[SelectedRow] = true;
        RowMask[SelectedRow] = false;
        UncoveredCount = 0;
        for (int c = 0; c < Columns; c++) if (!_columnClosed[c]) UncoveredCount++;

        var implicant = _matrix.Rows[SelectedRow];
        var step = new LzsStep
        {
            Index = _steps.Count + 1,
            Column = SelectedColumn,
            ColumnOnes = columnOnesBefore,
            Candidates = Candidates.ToArray(),
            Row = SelectedRow,
            Struck = struck,
            Remaining = UncoveredCount,
            Implicant = implicant.ToConjunction(_matrix.NVars),
            ColumnLabel = _matrix.Minterms[SelectedColumn].ToString()
        };
        _steps.Add(step);
        ClearSelection();
        return step;
    }

    /// <summary>Полный проход по правилам среды до исчерпания столбцов.</summary>
    public void RunAll()
    {
        int guard = 0;
        while (!IsComplete && guard++ <= Columns + 1)
        {
            if (!SelectByRules()) break;
            Commit();
        }
    }

    private void ClearSelection()
    {
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Columns; c++)
            {
                Elements[r, c].InSelectedColumn = false;
                Elements[r, c].InSelectedRow = false;
            }
        SelectedColumn = -1;
        SelectedRow = -1;
        Candidates = Array.Empty<LzsCandidate>();
        for (int r = 0; r < Rows; r++) RowMask[r] = _exactRows == null || _exactRows.Contains(r);
    }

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
