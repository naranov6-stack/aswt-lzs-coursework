namespace Aswt.Core;

/// <summary>
/// Импликантная матрица: строки — простые импликанты, столбцы — единичные наборы функции.
/// На пересечении стоит 1, если импликанта покрывает набор.
/// Матрица хранится в виде битовых масок строк, что позволяет выполнять
/// все операции маскирования за число слов, а не за число элементов.
/// </summary>
public sealed class CoverMatrix
{
    public CoverMatrix(int nVars, IReadOnlyList<Implicant> rows, IReadOnlyList<int> minterms)
    {
        NVars = nVars;
        Rows = rows;
        Minterms = minterms;
        ColumnCount = minterms.Count;

        // столбцы нумеруются локально: 0..ColumnCount-1
        var index = new Dictionary<int, int>(minterms.Count);
        for (int j = 0; j < minterms.Count; j++) index[minterms[j]] = j;

        RowMasks = new BitSet[rows.Count];
        for (int i = 0; i < rows.Count; i++)
        {
            var mask = new BitSet(ColumnCount);
            foreach (int m in rows[i].Covers.Indices())
                if (index.TryGetValue(m, out int j)) mask.Set(j);
            RowMasks[i] = mask;
        }

        ColumnRows = new List<int>[ColumnCount];
        for (int j = 0; j < ColumnCount; j++) ColumnRows[j] = new List<int>();
        for (int i = 0; i < rows.Count; i++)
            foreach (int j in RowMasks[i].Indices())
                ColumnRows[j].Add(i);

        AllColumns = new BitSet(ColumnCount);
        AllColumns.SetAll();
    }

    public int NVars { get; }
    public IReadOnlyList<Implicant> Rows { get; }
    public IReadOnlyList<int> Minterms { get; }
    public int ColumnCount { get; }
    public BitSet[] RowMasks { get; }
    public List<int>[] ColumnRows { get; }
    public BitSet AllColumns { get; }

    public int TermsLiterals(IEnumerable<int> rowIndices)
    {
        int total = 0;
        foreach (int i in rowIndices) total += Rows[i].Literals;
        return total;
    }

    /// <summary>Проверка полноты покрытия набора строк.</summary>
    public bool IsComplete(IEnumerable<int> rowIndices)
    {
        var covered = new BitSet(ColumnCount);
        foreach (int i in rowIndices) covered.OrInPlace(RowMasks[i]);
        return covered.Equals(AllColumns);
    }

    /// <summary>Строки, которые покрывают заданный столбец.</summary>
    public List<int> RowsCovering(int column) => ColumnRows[column];
}
