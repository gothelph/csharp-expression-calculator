using System.Globalization;
using System.Text;

Console.OutputEncoding = Encoding.UTF8;
if (args.Length == 0 || args[0] is "--help" or "-h")
{
    Console.WriteLine("dotnet run -- \"(1.5 + 2) * 4 - 2^3\"");
    return args.Length == 0 ? 2 : 0;
}

try
{
    var parser = new ExpressionParser(string.Join(" ", args));
    Console.WriteLine(parser.Evaluate().ToString("G29", CultureInfo.InvariantCulture));
    return 0;
}
catch (Exception error) when (error is FormatException or ArithmeticException)
{
    Console.Error.WriteLine($"Ошибка выражения: {error.Message}");
    return 1;
}

sealed class ExpressionParser(string text)
{
    private int position;
    private const int MaxDepth = 100;

    public decimal Evaluate()
    {
        if (text.Length > 4000)
            throw new FormatException("Выражение длиннее 4000 символов.");

        var result = ReadSum(0);
        SkipSpace();
        if (position != text.Length)
            throw Error($"Неожиданный символ '{text[position]}'");
        return result;
    }

    private decimal ReadSum(int depth)
    {
        var value = ReadProduct(depth);
        while (true)
        {
            if (Take('+'))
                value += ReadProduct(depth);
            else if (Take('-'))
                value -= ReadProduct(depth);
            else
                return value;
        }
    }

    private decimal ReadProduct(int depth)
    {
        var value = ReadUnary(depth);
        while (true)
        {
            if (Take('*'))
                value *= ReadUnary(depth);
            else if (Take('/'))
                value /= ReadUnary(depth);
            else
                return value;
        }
    }

    private decimal ReadUnary(int depth)
    {
        if (depth > MaxDepth)
            throw Error("Слишком много вложенных операций");
        if (Take('+'))
            return ReadUnary(depth + 1);
        if (Take('-'))
            return -ReadUnary(depth + 1);

        var value = ReadAtom(depth);
        return Take('^') ? Raise(value, ReadUnary(depth + 1)) : value;
    }

    private decimal ReadAtom(int depth)
    {
        if (Take('('))
        {
            var value = ReadSum(depth + 1);
            if (!Take(')'))
                throw Error("Ожидалась закрывающая скобка");
            return value;
        }

        var start = position;
        while (position < text.Length && char.IsAsciiDigit(text[position]))
            position++;
        if (position < text.Length && text[position] == '.')
        {
            position++;
            while (position < text.Length && char.IsAsciiDigit(text[position]))
                position++;
        }

        var number = text.AsSpan(start, position - start);
        if (!decimal.TryParse(number, NumberStyles.AllowDecimalPoint,
                              CultureInfo.InvariantCulture, out var result))
            throw Error("Ожидалось число, в том числе дробь с точкой");
        return result;
    }

    private static decimal Raise(decimal value, decimal exponent)
    {
        if (exponent != decimal.Truncate(exponent) || exponent is < -1000 or > 1000)
            throw new FormatException("Показатель степени должен быть целым числом от -1000 до 1000.");

        var power = (int)exponent;
        if (power < 0)
        {
            value = 1 / value;
            power = -power;
        }

        var result = 1m;
        while (power > 0)
        {
            if ((power & 1) != 0)
                result *= value;
            power >>= 1;
            if (power > 0)
                value *= value;
        }
        return result;
    }

    private bool Take(char character)
    {
        SkipSpace();
        if (position == text.Length || text[position] != character)
            return false;
        position++;
        return true;
    }

    private void SkipSpace()
    {
        while (position < text.Length && char.IsWhiteSpace(text[position]))
            position++;
    }

    private FormatException Error(string message) => new($"{message} (позиция {position + 1}).");
}
