using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Computers;

/// <summary>
/// Двухпроходный ассемблер для БЦВМ «Архитектор-16».
/// </summary>
/// <remarks>
/// Синтаксис:
/// <list type="bullet">
/// <item><description>Один оператор на строку; <c>;</c> начинает комментарий (вне строковых и символьных литералов).</description></item>
/// <item><description>Метки: <c>label:</c> отдельной строкой или перед инструкцией/директивой; имена меток нечувствительны к регистру.</description></item>
/// <item><description>Мнемоники нечувствительны к регистру: NOP, MOV, ADD, SUB, MUL, DIV, MOD, AND, OR, XOR, SHL, SHR,
/// NOT, NEG, CMP, JMP, JZ, JNZ, JL, JG, JB, JA, IN, OUT, WAIT, HLT, CALL, RET.</description></item>
/// <item><description>Двухоперандные операции: <c>OP a, b</c>; однооперандные (NOT, NEG, JMP, JZ, JNZ, JL, JG, JB, JA, CALL):
/// <c>OP a</c>; NOP, WAIT, HLT, RET — без операндов.</description></item>
/// <item><description>Операнды: регистры A, B, C, X, Y, Z, I, J (нечувствительны к регистру); целые литералы в десятичном
/// виде, <c>0x</c>-шестнадцатеричные, символьные <c>'A'</c> (ASCII); имена меток (непосредственные значения);
/// память <c>[&lt;expr&gt;]</c> — абсолютный адрес и <c>[&lt;регистр&gt;]</c> — косвенная адресация через регистр.</description></item>
/// <item><description>Директивы: <c>.org &lt;addr&gt;</c> (0..4095), <c>.word &lt;expr&gt;[, &lt;expr&gt;...]</c>,
/// <c>.str "TEXT"[, &lt;fg&gt;[, &lt;bg&gt;]]</c> (одно слово на символ: код символа | ((bg &lt;&lt; 4 | fg) &lt;&lt; 8),
/// по умолчанию fg=10, bg=0; поддерживаются экранирования <c>\"</c>, <c>\\</c>, <c>\n</c>, <c>\r</c>, <c>\t</c>, <c>\0</c>).</description></item>
/// <item><description>Метки разрешаются за два прохода; значения операндов и <c>.word</c> должны быть в диапазоне
/// -32768..65535; цвета — 0..15; символы — 0..255.</description></item>
/// </list>
/// </remarks>
public static class Archi16Assembler
{
    private const int InstructionWords = 4;
    private const int DefaultForeground = 10;
    private const int DefaultBackground = 0;
    private const int MinLiteralValue = -32768;
    private const int MaxLiteralValue = 65535;
    private const int MinColor = 0;
    private const int MaxColor = 15;
    private const int MaxCharCode = 255;
    private const int MinOperands = 1;
    private const int MaxStringArgs = 3;

    /// <summary>
    /// Транслирует исходный текст программы в образ слов для <see cref="Archi16Machine.LoadProgram"/>.
    /// </summary>
    /// <param name="name">Имя программы (сохраняется в <see cref="Archi16Program.Name"/>).</param>
    /// <param name="source">Исходный код на ассемблере «Архитектор-16».</param>
    /// <returns>Программа с массивом слов, обрезанным до последнего записанного слова.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="name"/> или <paramref name="source"/> равен null.</exception>
    /// <exception cref="FormatException">Синтаксическая ошибка, неразрешённая/повторная метка, недопустимое значение или
    /// превышение размера памяти; сообщение содержит номер строки.</exception>
    public static Archi16Program Assemble(string name, string source)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(source);

        var statements = new List<Statement>();
        var labels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        string[] lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        int address = 0;

        // Первый проход: метки, директивы и адреса инструкций.
        for (int index = 0; index < lines.Length; index++)
        {
            int lineNumber = index + 1;
            string line = StripComment(lines[index]).Trim();
            if (line.Length == 0)
            {
                continue;
            }

            while (true)
            {
                string? labelName = TryTakeLabel(ref line);
                if (labelName is null)
                {
                    break;
                }

                if (labels.ContainsKey(labelName))
                {
                    throw Error(lineNumber, $"Повторное определение метки '{labelName}'.");
                }

                labels.Add(labelName, address);
                line = line.TrimStart();
                if (line.Length == 0)
                {
                    break;
                }
            }

            if (line.Length == 0)
            {
                continue;
            }

            int split = IndexOfWhitespace(line);
            string mnemonic = (split < 0 ? line : line[..split]).ToUpperInvariant();
            string rest = split < 0 ? string.Empty : line[(split + 1)..].Trim();

            if (mnemonic == ".ORG")
            {
                string[] orgArgs = SplitArguments(rest);
                if (orgArgs.Length != 1)
                {
                    throw Error(lineNumber, "Директива .org требует ровно один аргумент.");
                }

                int orgAddress = ResolveValue(orgArgs[0], labels, lineNumber);
                if (orgAddress < 0 || orgAddress >= Archi16Machine.RamSize)
                {
                    throw Error(lineNumber, $".org: адрес {orgAddress} вне диапазона 0..{Archi16Machine.RamSize - 1}.");
                }

                address = orgAddress;
                continue;
            }

            if (mnemonic == ".WORD")
            {
                string[] wordArgs = SplitArguments(rest);
                if (wordArgs.Length < MinOperands)
                {
                    throw Error(lineNumber, "Директива .word требует хотя бы одно значение.");
                }

                EnsureFits(address, wordArgs.Length, lineNumber);
                statements.Add(new Statement
                {
                    Line = lineNumber,
                    Address = address,
                    IsInstruction = false,
                    Directive = ".WORD",
                    Args = wordArgs,
                });
                address += wordArgs.Length;
                continue;
            }

            if (mnemonic == ".STR")
            {
                string[] strArgs = SplitArguments(rest);
                if (strArgs.Length < MinOperands || strArgs.Length > MaxStringArgs)
                {
                    throw Error(lineNumber, "Директива .str ожидает \"TEXT\"[, fg[, bg]].");
                }

                int[] codes = ParseStringLiteral(strArgs[0], lineNumber);
                EnsureFits(address, codes.Length, lineNumber);
                statements.Add(new Statement
                {
                    Line = lineNumber,
                    Address = address,
                    IsInstruction = false,
                    Directive = ".STR",
                    Args = strArgs,
                });
                address += codes.Length;
                continue;
            }

            if (mnemonic.StartsWith('.'))
            {
                throw Error(lineNumber, $"Неизвестная директива '{mnemonic}'.");
            }

            if (!TryGetInstruction(mnemonic, out ushort opcode, out int operandCount))
            {
                throw Error(lineNumber, $"Неизвестная мнемоника '{mnemonic}'.");
            }

            string[] args = SplitArguments(rest);
            if (args.Length != operandCount)
            {
                throw Error(lineNumber, $"Инструкция {mnemonic} ожидает {operandCount} операнд(ов), получено {args.Length}.");
            }

            EnsureFits(address, InstructionWords, lineNumber);
            statements.Add(new Statement
            {
                Line = lineNumber,
                Address = address,
                IsInstruction = true,
                Opcode = opcode,
                OperandCount = operandCount,
                Args = args,
            });
            address += InstructionWords;
        }

        // Второй проход: кодирование с разрешением меток.
        var image = new ushort[Archi16Machine.RamSize];
        int endAddress = 0;

        foreach (Statement statement in statements)
        {
            int statementAddress = statement.Address;
            if (statement.IsInstruction)
            {
                ushort aMode = 0;
                ushort aValue = 0;
                ushort bMode = 0;
                ushort bValue = 0;

                if (statement.OperandCount >= 1)
                {
                    EncodeOperand(statement.Args[0], labels, statement.Line, out aMode, out aValue);
                }

                if (statement.OperandCount == 2)
                {
                    EncodeOperand(statement.Args[1], labels, statement.Line, out bMode, out bValue);
                }

                image[statementAddress] = statement.Opcode;
                image[statementAddress + 1] = (ushort)(aMode | (bMode << 2));
                image[statementAddress + 2] = aValue;
                image[statementAddress + 3] = bValue;
                endAddress = Math.Max(endAddress, statementAddress + InstructionWords);
            }
            else if (statement.Directive == ".WORD")
            {
                for (int i = 0; i < statement.Args.Length; i++)
                {
                    int value = ResolveValue(statement.Args[i], labels, statement.Line);
                    image[statementAddress + i] = unchecked((ushort)value);
                }

                endAddress = Math.Max(endAddress, statementAddress + statement.Args.Length);
            }
            else if (statement.Directive == ".STR")
            {
                int[] codes = ParseStringLiteral(statement.Args[0], statement.Line);
                int foreground = DefaultForeground;
                int background = DefaultBackground;
                if (statement.Args.Length >= 2)
                {
                    foreground = ResolveColor(statement.Args[1], labels, statement.Line, "fg");
                }

                if (statement.Args.Length >= 3)
                {
                    background = ResolveColor(statement.Args[2], labels, statement.Line, "bg");
                }

                int attribute = (background << 4) | foreground;
                for (int i = 0; i < codes.Length; i++)
                {
                    image[statementAddress + i] = (ushort)(codes[i] | (attribute << 8));
                }

                endAddress = Math.Max(endAddress, statementAddress + codes.Length);
            }
        }

        var words = new ushort[endAddress];
        Array.Copy(image, words, endAddress);
        return new Archi16Program(name, words);
    }

    private static string StripComment(string line)
    {
        bool inString = false;
        bool inChar = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (inString)
            {
                if (c == '\\')
                {
                    i++;
                    continue;
                }

                if (c == '"')
                {
                    inString = false;
                }

                continue;
            }

            if (inChar)
            {
                if (c == '\\')
                {
                    i++;
                    continue;
                }

                if (c == '\'')
                {
                    inChar = false;
                }

                continue;
            }

            if (c == '"')
            {
                inString = true;
                continue;
            }

            if (c == '\'')
            {
                inChar = true;
                continue;
            }

            if (c == ';')
            {
                return line[..i];
            }
        }

        return line;
    }

    private static string? TryTakeLabel(ref string text)
    {
        if (text.Length == 0 || !IsIdentifierStart(text[0]))
        {
            return null;
        }

        int position = 1;
        while (position < text.Length && IsIdentifierPart(text[position]))
        {
            position++;
        }

        int nameEnd = position;
        while (position < text.Length && char.IsWhiteSpace(text[position]))
        {
            position++;
        }

        if (position >= text.Length || text[position] != ':')
        {
            return null;
        }

        string label = text[..nameEnd];
        text = text[(position + 1)..].TrimStart();
        return label;
    }

    private static int IndexOfWhitespace(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                return i;
            }
        }

        return -1;
    }

    private static string[] SplitArguments(string rest)
    {
        if (rest.Length == 0)
        {
            return Array.Empty<string>();
        }

        var parts = new List<string>();
        var current = new StringBuilder();
        bool inString = false;
        bool inChar = false;
        int bracketDepth = 0;

        for (int i = 0; i < rest.Length; i++)
        {
            char c = rest[i];
            if (inString)
            {
                current.Append(c);
                if (c == '\\' && i + 1 < rest.Length)
                {
                    current.Append(rest[++i]);
                    continue;
                }

                if (c == '"')
                {
                    inString = false;
                }

                continue;
            }

            if (inChar)
            {
                current.Append(c);
                if (c == '\\' && i + 1 < rest.Length)
                {
                    current.Append(rest[++i]);
                    continue;
                }

                if (c == '\'')
                {
                    inChar = false;
                }

                continue;
            }

            if (c == '"')
            {
                inString = true;
                current.Append(c);
                continue;
            }

            if (c == '\'')
            {
                inChar = true;
                current.Append(c);
                continue;
            }

            if (c == '[')
            {
                bracketDepth++;
                current.Append(c);
                continue;
            }

            if (c == ']')
            {
                bracketDepth--;
                current.Append(c);
                continue;
            }

            if (c == ',' && bracketDepth == 0)
            {
                parts.Add(current.ToString().Trim());
                current.Clear();
                continue;
            }

            current.Append(c);
        }

        parts.Add(current.ToString().Trim());
        return parts.ToArray();
    }

    private static int[] ParseStringLiteral(string token, int lineNumber)
    {
        if (token.Length < 2 || token[0] != '"' || token[^1] != '"')
        {
            throw Error(lineNumber, $"Ожидалась строка в кавычках, получено '{token}'.");
        }

        var codes = new List<int>();
        int position = 1;
        int end = token.Length - 1;
        while (position < end)
        {
            char c = token[position];
            if (c == '\\')
            {
                position++;
                if (position >= end)
                {
                    throw Error(lineNumber, "Незавершённая escape-последовательность в строке.");
                }

                int decoded = DecodeEscape(token[position]);
                if (decoded < 0)
                {
                    throw Error(lineNumber, $"Неизвестная escape-последовательность '\\{token[position]}'.");
                }

                codes.Add(decoded);
                position++;
                continue;
            }

            if (c == '"')
            {
                throw Error(lineNumber, "Неэкранированная кавычка в строке.");
            }

            if (c > MaxCharCode)
            {
                throw Error(lineNumber, $"Символ '{c}' вне поддерживаемого диапазона 0..{MaxCharCode}.");
            }

            codes.Add(c);
            position++;
        }

        return codes.ToArray();
    }

    private static int DecodeEscape(char symbol)
    {
        switch (symbol)
        {
            case '\\':
                return '\\';
            case '"':
                return '"';
            case '\'':
                return '\'';
            case 'n':
                return '\n';
            case 'r':
                return '\r';
            case 't':
                return '\t';
            case '0':
                return 0;
            default:
                return -1;
        }
    }

    private static void EncodeOperand(
        string token,
        IReadOnlyDictionary<string, int> labels,
        int lineNumber,
        out ushort mode,
        out ushort value)
    {
        string text = token.Trim();
        if (text.Length == 0)
        {
            throw Error(lineNumber, "Пустой операнд.");
        }

        if (text[0] == '[')
        {
            if (text[^1] != ']')
            {
                throw Error(lineNumber, $"Незакрытая скобка в операнде '{text}'.");
            }

            string inner = text[1..^1].Trim();
            if (inner.Length == 0)
            {
                throw Error(lineNumber, "Пустая ссылка на память '[]'.");
            }

            if (TryGetRegister(inner, out int indirectRegister))
            {
                mode = Archi16Machine.ModeRegisterIndirect;
                value = (ushort)indirectRegister;
                return;
            }

            mode = Archi16Machine.ModeMemoryAbsolute;
            value = unchecked((ushort)ResolveValue(inner, labels, lineNumber));
            return;
        }

        if (TryGetRegister(text, out int directRegister))
        {
            mode = Archi16Machine.ModeRegister;
            value = (ushort)directRegister;
            return;
        }

        mode = Archi16Machine.ModeImmediate;
        value = unchecked((ushort)ResolveValue(text, labels, lineNumber));
    }

    private static bool TryGetRegister(string token, out int index)
    {
        switch (token.ToUpperInvariant())
        {
            case "A":
                index = Archi16Machine.RegisterA;
                return true;
            case "B":
                index = Archi16Machine.RegisterB;
                return true;
            case "C":
                index = Archi16Machine.RegisterC;
                return true;
            case "X":
                index = Archi16Machine.RegisterX;
                return true;
            case "Y":
                index = Archi16Machine.RegisterY;
                return true;
            case "Z":
                index = Archi16Machine.RegisterZ;
                return true;
            case "I":
                index = Archi16Machine.RegisterI;
                return true;
            case "J":
                index = Archi16Machine.RegisterJ;
                return true;
            default:
                index = -1;
                return false;
        }
    }

    private static int ResolveValue(string expression, IReadOnlyDictionary<string, int> labels, int lineNumber)
    {
        string token = expression.Trim();
        if (token.Length == 0)
        {
            throw Error(lineNumber, "Пустое значение операнда.");
        }

        if (token[0] == '\'' || IsNumericStart(token[0]))
        {
            if (!TryParseLiteral(token, out long parsed))
            {
                throw Error(lineNumber, $"Некорректное числовое значение '{token}'.");
            }

            if (parsed < MinLiteralValue || parsed > MaxLiteralValue)
            {
                throw Error(lineNumber, $"Значение {parsed} вне диапазона {MinLiteralValue}..{MaxLiteralValue}.");
            }

            return (int)parsed;
        }

        if (IsIdentifier(token))
        {
            if (labels.TryGetValue(token, out int labelAddress))
            {
                return labelAddress;
            }

            throw Error(lineNumber, $"Неизвестная метка '{token}'.");
        }

        throw Error(lineNumber, $"Некорректный операнд '{token}'.");
    }

    private static int ResolveColor(
        string expression,
        IReadOnlyDictionary<string, int> labels,
        int lineNumber,
        string role)
    {
        int value = ResolveValue(expression, labels, lineNumber);
        if (value < MinColor || value > MaxColor)
        {
            throw Error(lineNumber, $"Цвет {role}={value} вне диапазона {MinColor}..{MaxColor}.");
        }

        return value;
    }

    private static bool TryParseLiteral(string token, out long value)
    {
        value = 0;
        if (token.Length == 0)
        {
            return false;
        }

        if (token[0] == '\'')
        {
            int position = 1;
            if (position >= token.Length)
            {
                return false;
            }

            int code;
            if (token[position] == '\\')
            {
                position++;
                if (position >= token.Length)
                {
                    return false;
                }

                code = DecodeEscape(token[position]);
                if (code < 0)
                {
                    return false;
                }

                position++;
            }
            else
            {
                if (token[position] == '\'')
                {
                    return false;
                }

                code = token[position];
                position++;
            }

            if (position != token.Length - 1 || token[position] != '\'' || code > MaxCharCode)
            {
                return false;
            }

            value = code;
            return true;
        }

        bool negative = false;
        string body = token;
        if (body[0] == '+' || body[0] == '-')
        {
            negative = body[0] == '-';
            body = body[1..];
            if (body.Length == 0)
            {
                return false;
            }
        }

        if (body.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            string hex = body[2..];
            if (hex.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < hex.Length; i++)
            {
                if (!IsHexDigit(hex[i]))
                {
                    return false;
                }
            }

            if (!long.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out long hexValue))
            {
                return false;
            }

            value = negative ? -hexValue : hexValue;
            return true;
        }

        if (!long.TryParse(body, NumberStyles.None, CultureInfo.InvariantCulture, out long decimalValue))
        {
            return false;
        }

        value = negative ? -decimalValue : decimalValue;
        return true;
    }

    private static bool TryGetInstruction(string mnemonic, out ushort opcode, out int operandCount)
    {
        switch (mnemonic)
        {
            case "NOP":
                opcode = Archi16Machine.OpcodeNop;
                operandCount = 0;
                return true;
            case "MOV":
                opcode = Archi16Machine.OpcodeMov;
                operandCount = 2;
                return true;
            case "ADD":
                opcode = Archi16Machine.OpcodeAdd;
                operandCount = 2;
                return true;
            case "SUB":
                opcode = Archi16Machine.OpcodeSub;
                operandCount = 2;
                return true;
            case "MUL":
                opcode = Archi16Machine.OpcodeMul;
                operandCount = 2;
                return true;
            case "DIV":
                opcode = Archi16Machine.OpcodeDiv;
                operandCount = 2;
                return true;
            case "MOD":
                opcode = Archi16Machine.OpcodeMod;
                operandCount = 2;
                return true;
            case "AND":
                opcode = Archi16Machine.OpcodeAnd;
                operandCount = 2;
                return true;
            case "OR":
                opcode = Archi16Machine.OpcodeOr;
                operandCount = 2;
                return true;
            case "XOR":
                opcode = Archi16Machine.OpcodeXor;
                operandCount = 2;
                return true;
            case "SHL":
                opcode = Archi16Machine.OpcodeShl;
                operandCount = 2;
                return true;
            case "SHR":
                opcode = Archi16Machine.OpcodeShr;
                operandCount = 2;
                return true;
            case "NOT":
                opcode = Archi16Machine.OpcodeNot;
                operandCount = 1;
                return true;
            case "NEG":
                opcode = Archi16Machine.OpcodeNeg;
                operandCount = 1;
                return true;
            case "CMP":
                opcode = Archi16Machine.OpcodeCmp;
                operandCount = 2;
                return true;
            case "JMP":
                opcode = Archi16Machine.OpcodeJmp;
                operandCount = 1;
                return true;
            case "JZ":
                opcode = Archi16Machine.OpcodeJz;
                operandCount = 1;
                return true;
            case "JNZ":
                opcode = Archi16Machine.OpcodeJnz;
                operandCount = 1;
                return true;
            case "JL":
                opcode = Archi16Machine.OpcodeJl;
                operandCount = 1;
                return true;
            case "JG":
                opcode = Archi16Machine.OpcodeJg;
                operandCount = 1;
                return true;
            case "JB":
                opcode = Archi16Machine.OpcodeJb;
                operandCount = 1;
                return true;
            case "JA":
                opcode = Archi16Machine.OpcodeJa;
                operandCount = 1;
                return true;
            case "IN":
                opcode = Archi16Machine.OpcodeIn;
                operandCount = 2;
                return true;
            case "OUT":
                opcode = Archi16Machine.OpcodeOut;
                operandCount = 2;
                return true;
            case "WAIT":
                opcode = Archi16Machine.OpcodeWait;
                operandCount = 0;
                return true;
            case "HLT":
                opcode = Archi16Machine.OpcodeHlt;
                operandCount = 0;
                return true;
            case "CALL":
                opcode = Archi16Machine.OpcodeCall;
                operandCount = 1;
                return true;
            case "RET":
                opcode = Archi16Machine.OpcodeRet;
                operandCount = 0;
                return true;
            default:
                opcode = 0;
                operandCount = 0;
                return false;
        }
    }

    private static bool IsIdentifierStart(char c)
    {
        return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '_';
    }

    private static bool IsIdentifierPart(char c)
    {
        return IsIdentifierStart(c) || (c >= '0' && c <= '9');
    }

    private static bool IsIdentifier(string token)
    {
        if (token.Length == 0 || !IsIdentifierStart(token[0]))
        {
            return false;
        }

        for (int i = 1; i < token.Length; i++)
        {
            if (!IsIdentifierPart(token[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsNumericStart(char c)
    {
        return (c >= '0' && c <= '9') || c == '-' || c == '+';
    }

    private static bool IsHexDigit(char c)
    {
        return (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
    }

    private static void EnsureFits(int address, int wordCount, int lineNumber)
    {
        if (address + wordCount > Archi16Machine.RamSize)
        {
            throw Error(lineNumber, $"Программа выходит за пределы памяти ({Archi16Machine.RamSize} слов).");
        }
    }

    private static FormatException Error(int lineNumber, string message)
    {
        return new FormatException($"Строка {lineNumber}: {message}");
    }

    private sealed class Statement
    {
        public int Line { get; init; }

        public int Address { get; init; }

        public bool IsInstruction { get; init; }

        public ushort Opcode { get; init; }

        public int OperandCount { get; init; }

        public string Directive { get; init; } = string.Empty;

        public string[] Args { get; init; } = Array.Empty<string>();
    }
}
