using System.Text;

namespace KujialeJsonPostProcessor.Core;

/// <summary>按原始字符精确解析十进制整数，避免 double/decimal 先舍入或下溢后再判断。</summary>
internal static class ExactNumberParser
{
    public static bool TryParseInt32(string? text, out int value)
    {
        value = 0;
        if (text is null) return false;
        string s = text.Trim();
        if (s.Length == 0) return false;

        int index = 0;
        bool negative = false;
        if (s[index] is '+' or '-')
        {
            negative = s[index] == '-';
            index++;
            if (index == s.Length) return false;
        }

        var digits = new StringBuilder(s.Length);
        int fractionalDigits = 0;
        bool decimalPointSeen = false;
        bool digitSeen = false;
        while (index < s.Length)
        {
            char c = s[index];
            if (c is >= '0' and <= '9')
            {
                digits.Append(c);
                digitSeen = true;
                if (decimalPointSeen) fractionalDigits++;
                index++;
                continue;
            }
            if (c == '.' && !decimalPointSeen)
            {
                decimalPointSeen = true;
                index++;
                continue;
            }
            break;
        }
        if (!digitSeen) return false;

        long exponent = 0;
        if (index < s.Length && s[index] is 'e' or 'E')
        {
            index++;
            bool exponentNegative = false;
            if (index < s.Length && s[index] is '+' or '-')
            {
                exponentNegative = s[index] == '-';
                index++;
            }
            int exponentStart = index;
            long cap = (long)s.Length + 32L;
            while (index < s.Length && s[index] is >= '0' and <= '9')
            {
                int digit = s[index] - '0';
                exponent = exponent > (cap - digit) / 10L ? cap : exponent * 10L + digit;
                index++;
            }
            if (index == exponentStart) return false;
            if (exponentNegative) exponent = -exponent;
        }
        if (index != s.Length) return false;

        int first = 0;
        while (first < digits.Length && digits[first] == '0') first++;
        if (first == digits.Length) return true; // 任意写法的正负零都精确等于 0。

        int significantLength = digits.Length - first;
        long scale = exponent - (long)fractionalDigits;
        long integerLength;
        int mantissaIntegerDigits;
        if (scale >= 0)
        {
            integerLength = significantLength + scale;
            mantissaIntegerDigits = significantLength;
        }
        else
        {
            long removedDigits = -scale;
            if (removedDigits >= significantLength) return false;
            for (long i = 0; i < removedDigits; i++)
            {
                if (digits[digits.Length - 1 - (int)i] != '0') return false;
            }
            integerLength = significantLength - removedDigits;
            mantissaIntegerDigits = (int)integerLength;
        }

        // 只需最多 10 位即可判断是否落在 Int32 范围，避免构造大整数或巨大指数幂。
        if (integerLength <= 0 || integerLength > 10) return false;
        long number = 0;
        for (int i = 0; i < mantissaIntegerDigits; i++)
            number = number * 10L + (digits[first + i] - '0');
        if (scale >= 0)
        {
            for (long i = 0; i < scale; i++) number *= 10L;
        }
        if (negative) number = -number;
        if (number < int.MinValue || number > int.MaxValue) return false;
        value = (int)number;
        return true;
    }
}
