namespace Aswt.Core;

/// <summary>Один такт жадного алгоритма поиска покрытия (по методичке, занятие 2).</summary>
public sealed class GreedyStep
{
    public int Index { get; init; }

    /// <summary>Выбранный столбец (набор, покрытый минимальным числом импликант).</summary>
    public int Column { get; init; }

    /// <summary>Число единиц в выбранном столбце среди незамаскированных.</summary>
    public int ColumnOnes { get; init; }

    /// <summary>Строки-кандидаты, покрывающие выбранный столбец.</summary>
    public IReadOnlyList<int> Candidates { get; init; } = Array.Empty<int>();

    /// <summary>Выбранная строка (импликанта с максимальным покрытием).</summary>
    public int ChosenRow { get; init; }

    /// <summary>Сколько новых столбцов закрыла выбранная строка.</summary>
    public int CoveredNow { get; init; }

    /// <summary>Сколько столбцов осталось незакрытыми после такта.</summary>
    public int Remaining { get; init; }
}

public sealed class GreedyResult
{
    public List<int> Rows { get; } = new();
    public List<GreedyStep> Steps { get; } = new();
    public int Terms => Rows.Count;
    public int Literals { get; set; }
    public bool Complete { get; set; }
}

/// <summary>
/// Жадный алгоритм поиска минимального покрытия импликантной матрицы,
/// воспроизводящий алгоритм ЛЗС из методички (занятие 2):
///   1) найти столбец с минимальным числом единиц;
///   2) среди строк, покрывающих этот столбец, выбрать строку с максимальным числом единиц;
///   3) ввести импликанту в решение, наложить горизонтальную маску;
///   4) повторять, пока не закрыты все столбцы.
/// Алгоритм полиномиален, но не гарантирует минимальность покрытия.
/// </summary>
public static class GreedyCover
{
    public static GreedyResult Solve(CoverMatrix matrix)
    {
        var result = new GreedyResult();
        var uncovered = new BitSet(matrix.AllColumns);

        int guard = 0;
        while (!uncovered.IsEmpty && guard++ < matrix.ColumnCount + 1)
        {
            // шаг 1: столбец с минимальным числом единиц среди незамаскированных
            int bestColumn = -1;
            int bestOnes = int.MaxValue;
            for (int j = 0; j < matrix.ColumnCount; j++)
            {
                if (!uncovered[j]) continue;
                var rows = matrix.ColumnRows[j];
                if (rows.Count == 0) continue;
                if (rows.Count < bestOnes)
                {
                    bestOnes = rows.Count;
                    bestColumn = j;
                    if (bestOnes == 1) break; // меньше быть не может
                }
            }

            if (bestColumn < 0) break; // покрытие невозможно

            // шаг 2: строка с максимальным числом единиц среди кандидатов
            var candidates = matrix.ColumnRows[bestColumn];
            int chosen = -1;
            int bestCover = -1;
            foreach (int row in candidates)
            {
                int cover = matrix.RowMasks[row].AndWith(uncovered).Count;
                if (cover > bestCover)
                {
                    bestCover = cover;
                    chosen = row;
                }
            }

            if (chosen < 0) break;

            var before = uncovered.Count;
            uncovered.AndNotInPlace(matrix.RowMasks[chosen]);
            result.Rows.Add(chosen);
            result.Steps.Add(new GreedyStep
            {
                Index = result.Steps.Count + 1,
                Column = bestColumn,
                ColumnOnes = bestOnes,
                Candidates = candidates.ToArray(),
                ChosenRow = chosen,
                CoveredNow = before - uncovered.Count,
                Remaining = uncovered.Count
            });
        }

        result.Complete = uncovered.IsEmpty;
        result.Literals = matrix.TermsLiterals(result.Rows);
        return result;
    }
}
