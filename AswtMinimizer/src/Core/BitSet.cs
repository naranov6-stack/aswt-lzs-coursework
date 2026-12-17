using System.Numerics;
using System.Text;

namespace Aswt.Core;

/// <summary>
/// Компактный битовый набор фиксированной длины.
/// Используется для представления множеств наборов (столбцов импликантной матрицы)
/// и импликант (строк). Операции реализованы над массивом 64-битных слов,
/// поэтому один набор из 256 столбцов занимает 32 байта и обрабатывается
/// за 4 машинных операции.
/// </summary>
public sealed class BitSet : IEquatable<BitSet>
{
    private readonly ulong[] _words;
    private readonly int _length;

    public BitSet(int length)
    {
        if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
        _length = length;
        _words = new ulong[(length + 63) >> 6];
    }

    public BitSet(BitSet other)
    {
        _length = other._length;
        _words = (ulong[])other._words.Clone();
    }

    public int Length => _length;

    /// <summary>Количество установленных битов.</summary>
    public int Count
    {
        get
        {
            int total = 0;
            foreach (ulong w in _words) total += BitOperations.PopCount(w);
            return total;
        }
    }

    public bool this[int index]
    {
        get => (_words[index >> 6] & (1UL << (index & 63))) != 0;
        set
        {
            if (value) _words[index >> 6] |= 1UL << (index & 63);
            else _words[index >> 6] &= ~(1UL << (index & 63));
        }
    }

    public void Set(int index) => _words[index >> 6] |= 1UL << (index & 63);
    public void Clear(int index) => _words[index >> 6] &= ~(1UL << (index & 63));

    public void SetAll()
    {
        for (int i = 0; i < _words.Length; i++) _words[i] = ulong.MaxValue;
        Trim();
    }

    public void ClearAll() => Array.Clear(_words);

    private void Trim()
    {
        int rem = _length & 63;
        if (rem != 0 && _words.Length > 0)
            _words[^1] &= (1UL << rem) - 1;
    }

    public bool IsEmpty => Count == 0;

    public BitSet AndWith(BitSet other)
    {
        var r = new BitSet(_length);
        for (int i = 0; i < _words.Length; i++) r._words[i] = _words[i] & other._words[i];
        return r;
    }

    public BitSet OrWith(BitSet other)
    {
        var r = new BitSet(_length);
        for (int i = 0; i < _words.Length; i++) r._words[i] = _words[i] | other._words[i];
        return r;
    }

    public BitSet AndNot(BitSet other)
    {
        var r = new BitSet(_length);
        for (int i = 0; i < _words.Length; i++) r._words[i] = _words[i] & ~other._words[i];
        return r;
    }

    public void OrInPlace(BitSet other)
    {
        for (int i = 0; i < _words.Length; i++) _words[i] |= other._words[i];
    }

    public void AndInPlace(BitSet other)
    {
        for (int i = 0; i < _words.Length; i++) _words[i] &= other._words[i];
    }

    public void AndNotInPlace(BitSet other)
    {
        for (int i = 0; i < _words.Length; i++) _words[i] &= ~other._words[i];
    }

    /// <summary>Проверка «this является подмножеством other».</summary>
    public bool IsSubsetOf(BitSet other)
    {
        for (int i = 0; i < _words.Length; i++)
            if ((_words[i] & ~other._words[i]) != 0) return false;
        return true;
    }

    public bool Intersects(BitSet other)
    {
        for (int i = 0; i < _words.Length; i++)
            if ((_words[i] & other._words[i]) != 0) return true;
        return false;
    }

    public IEnumerable<int> Indices()
    {
        for (int wi = 0; wi < _words.Length; wi++)
        {
            ulong w = _words[wi];
            while (w != 0)
            {
                int bit = BitOperations.TrailingZeroCount(w);
                yield return (wi << 6) + bit;
                w &= w - 1;
            }
        }
    }

    public int FirstIndex()
    {
        for (int wi = 0; wi < _words.Length; wi++)
            if (_words[wi] != 0) return (wi << 6) + BitOperations.TrailingZeroCount(_words[wi]);
        return -1;
    }

    public bool Equals(BitSet? other)
    {
        if (other is null || other._length != _length) return false;
        for (int i = 0; i < _words.Length; i++)
            if (_words[i] != other._words[i]) return false;
        return true;
    }

    public override bool Equals(object? obj) => Equals(obj as BitSet);

    public override int GetHashCode()
    {
        unchecked
        {
            int h = 17;
            foreach (ulong w in _words) h = h * 31 + (int)(w ^ (w >> 32));
            return h;
        }
    }

    public override string ToString()
    {
        var sb = new StringBuilder(_length);
        for (int i = 0; i < _length; i++) sb.Append(this[i] ? '1' : '0');
        return sb.ToString();
    }
}
