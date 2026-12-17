using System.Numerics;
using System.Text;

namespace Aswt.Core;

/// <summary>
/// Простая импликанта булевой функции от n переменных.
/// Хранится в виде пары (маска, значение): если бит i маски равен 1,
/// то переменная x(i+1) входит в конъюнкцию, а её значение задаётся битом i значения.
/// Например, для n = 3 пара Mask = 101b, Value = 001b означает x1·¬x2.
/// </summary>
public sealed class Implicant
{
    public Implicant(int mask, int value, BitSet covers)
    {
        Mask = mask;
        Value = value;
        Covers = covers;
    }

    /// <summary>Биты фиксированных переменных.</summary>
    public int Mask { get; }

    /// <summary>Значения фиксированных переменных.</summary>
    public int Value { get; }

    /// <summary>Множество наборов (или столбцов матрицы), покрываемых импликантой.</summary>
    public BitSet Covers { get; }

    /// <summary>Число букв в конъюнкции (ранг импликанты).</summary>
    public int Literals => BitOperations.PopCount((uint)Mask);

    public bool CoversIndex(int index) => Covers[index];

    /// <summary>Строковое представление конъюнкции, например «x1·¬x3».</summary>
    public string ToConjunction(int nVars, bool subscript = true)
    {
        if (Mask == 0) return "1";
        var sb = new StringBuilder();
        for (int i = 0; i < nVars; i++)
        {
            if ((Mask & (1 << i)) == 0) continue;
            if (sb.Length > 0) sb.Append('·');
            if ((Value & (1 << i)) == 0) sb.Append('¬');
            sb.Append('x');
            sb.Append(subscript ? SubscriptDigit(i + 1) : (i + 1).ToString());
        }
        return sb.ToString();
    }

    public static string SubscriptDigit(int value)
    {
        const string digits = "₀₁₂₃₄₅₆₇₈₉";
        var s = value.ToString();
        var sb = new StringBuilder(s.Length);
        foreach (char c in s) sb.Append(digits[c - '0']);
        return sb.ToString();
    }

    public override string ToString() => $"m{Convert.ToString(Mask, 2)}/{Convert.ToString(Value, 2)}";
}

/// <summary>
/// Метод Квайна — Мак-Класки: построение множества простых импликант
/// по совершенной ДНФ (списку единичных наборов).
/// </summary>
public static class QuineMcCluskey
{
    /// <summary>
    /// Возвращает простые импликанты функции, заданной множеством единичных наборов.
    /// Реализация основана на последовательном склеивании соседних импликант
    /// и использует битовые маски, что даёт сложность, близкую к O(k²) на слой,
    /// где k — число импликант текущего ранга.
    /// </summary>
    public static List<Implicant> PrimeImplicants(int nVars, IEnumerable<int> onSet)
    {
        if (nVars is < 1 or > 12) throw new ArgumentOutOfRangeException(nameof(nVars));
        int universe = 1 << nVars;
        int fullMask = universe - 1;

        var current = new Dictionary<(int Mask, int Value), BitSet>();
        foreach (int m in onSet.Distinct())
        {
            if (m < 0 || m >= universe) throw new ArgumentOutOfRangeException(nameof(onSet));
            var covers = new BitSet(universe);
            covers.Set(m);
            current[(fullMask, m)] = covers;
        }

        var primes = new List<Implicant>();
        var primeKeys = new HashSet<(int, int)>();

        while (current.Count > 0)
        {
            var used = new HashSet<(int Mask, int Value)>();
            var next = new Dictionary<(int Mask, int Value), BitSet>();

            // группируем по маске: склеиваться могут только импликанты с одинаковой маской
            var byMask = new Dictionary<int, List<(int Value, BitSet Covers)>>();
            foreach (var kv in current)
            {
                if (!byMask.TryGetValue(kv.Key.Mask, out var list))
                    byMask[kv.Key.Mask] = list = new List<(int, BitSet)>();
                list.Add((kv.Key.Value, kv.Value));
            }

            foreach (var (mask, list) in byMask)
            {
                // значения внутри группы сортируем — так пары находятся быстрее
                list.Sort((a, b) => a.Value.CompareTo(b.Value));
                for (int i = 0; i < list.Count; i++)
                {
                    for (int j = i + 1; j < list.Count; j++)
                    {
                        int diff = list[i].Value ^ list[j].Value;
                        if (BitOperations.PopCount((uint)diff) != 1) continue;
                        if ((diff & mask) == 0) continue; // различие вне фиксированных битов невозможно

                        used.Add((mask, list[i].Value));
                        used.Add((mask, list[j].Value));

                        int newMask = mask & ~diff;
                        int newValue = list[i].Value & ~diff;
                        var covers = new BitSet(list[i].Covers);
                        covers.OrInPlace(list[j].Covers);

                        var key = (newMask, newValue);
                        if (next.TryGetValue(key, out var existing)) existing.OrInPlace(covers);
                        else next[key] = covers;
                    }
                }
            }

            foreach (var kv in current)
            {
                if (used.Contains(kv.Key)) continue;
                if (primeKeys.Add((kv.Key.Mask, kv.Key.Value)))
                    primes.Add(new Implicant(kv.Key.Mask, kv.Key.Value, kv.Value));
            }

            current = next;
        }

        // детерминированный порядок: сначала короткие импликанты (больше покрытие)
        primes.Sort((a, b) =>
        {
            int c = a.Literals.CompareTo(b.Literals);
            if (c != 0) return c;
            c = b.Covers.Count.CompareTo(a.Covers.Count);
            if (c != 0) return c;
            c = a.Mask.CompareTo(b.Mask);
            return c != 0 ? c : a.Value.CompareTo(b.Value);
        });
        return primes;
    }

    /// <summary>
    /// Проверка: покрывает ли множество импликант все единичные наборы функции.
    /// </summary>
    public static bool CoversAll(IEnumerable<Implicant> chosen, IEnumerable<int> onSet, int universe)
    {
        var covered = new BitSet(universe);
        foreach (var imp in chosen) covered.OrInPlace(imp.Covers);
        foreach (int m in onSet)
            if (!covered[m]) return false;
        return true;
    }
}
