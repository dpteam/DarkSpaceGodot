using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Hashing;

/// <summary>
/// Инкрементальный CRC-32 (IEEE 802.3, отражённый полином 0xEDB88320) на таблице slicing-by-8.
/// </summary>
/// <remarks>
/// <para>
/// Перенос утилиты контрольных сумм из XNA-эпохи проекта в engine-free ядро. Алгоритм целиком
/// детерминирован: таблицы строятся из полинома, нет зависимости от <see cref="System.Random"/>,
/// времени, хеш-кодов рантайма и порядка байтов платформы (чтение — явно little-endian).
/// </para>
/// <para>
/// Экземпляр — изменяемая структура: состояние живёт в самом значении, поэтому вычисление
/// не аллоцирует память и не требует блокировок. Структура <b>не потокобезопасна</b>: для
/// параллельных потоков создавайте отдельный экземпляр (<see cref="Create"/>).
/// </para>
/// <para>
/// Значение получается как <see cref="GetValue"/> — состояние после XOR с 0xFFFFFFFF,
/// то есть классическая проверка «пусто = 00000000», <c>"123456789" = CBF43926</c>.
/// </para>
/// </remarks>
public struct Crc32
{
    /// <summary>Отражённый полином CRC-32 IEEE 802.3 (0x04C11DB7 в обратном порядке бит).</summary>
    private const uint ReflectedPolynomial = 0xEDB88320u;

    /// <summary>Начальное состояние аккумулятора до XOR с 0xFFFFFFFF.</summary>
    private const uint InitialState = 0xFFFFFFFFu;

    /// <summary>Финальный XOR, приводящий состояние к классическому значению CRC-32.</summary>
    private const uint FinalXor = 0xFFFFFFFFu;

    /// <summary>Количество срезов таблицы для slicing-by-8.</summary>
    private const int SliceCount = 8;

    /// <summary>Размер одной таблицы-среза (256 записей на байт).</summary>
    private const int TableSize = 256;

    /// <summary>Сколько байт обрабатывает один шаг slicing-by-8.</summary>
    private const int SliceBytes = 8;

    /// <summary>
    /// Таблицы slicing-by-8: срез 0 — базовая таблица, срезы 1..7 — производные (8 × 256 записей).
    /// </summary>
    private static readonly uint[][] SlicingTables = CreateSlicingTables();

    /// <summary>Строгий UTF-8 для текстового входа (без замены невалидных последовательностей).</summary>
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private uint _state;

    /// <summary>Создаёт готовый к обновлению экземпляр (состояние 0xFFFFFFFF).</summary>
    /// <returns>Новый аккумулятор CRC-32.</returns>
    public static Crc32 Create()
    {
        Crc32 crc = default;
        crc.Init();
        return crc;
    }

    /// <summary>Сбрасывает состояние в начальное, чтобы начать новую контрольную сумму.</summary>
    public void Init() => _state = InitialState;

    /// <summary>Добавляет байты в контрольную сумму.</summary>
    /// <param name="data">Байты; <see langword="null"/> недопустим.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="data"/> равен <see langword="null"/>.</exception>
    public void Update(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        Update(data.AsSpan());
    }

    /// <summary>Добавляет байты в контрольную сумму.</summary>
    /// <param name="data">Байты очередного фрагмента (порядок фрагментов важен).</param>
    public void Update(ReadOnlySpan<byte> data)
    {
        uint state = _state;
        int index = 0;

        // Основной цикл: 8 байт за шаг, вместо 8 обращений к таблице по байту.
        while (data.Length - index >= SliceBytes)
        {
            uint low = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(index, 4));
            uint high = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(index + 4, 4));
            state ^= low;
            state = SlicingTables[7][(int)(state & 0xFF)]
                ^ SlicingTables[6][(int)((state >> 8) & 0xFF)]
                ^ SlicingTables[5][(int)((state >> 16) & 0xFF)]
                ^ SlicingTables[4][(int)(state >> 24)]
                ^ SlicingTables[3][(int)(high & 0xFF)]
                ^ SlicingTables[2][(int)((high >> 8) & 0xFF)]
                ^ SlicingTables[1][(int)((high >> 16) & 0xFF)]
                ^ SlicingTables[0][(int)(high >> 24)];
            index += SliceBytes;
        }

        // Хвост меньше 8 байт — побайтно по базовой таблице.
        for (; index < data.Length; index++)
        {
            state = (state >> 8) ^ SlicingTables[0][(int)((state ^ data[index]) & 0xFF)];
        }

        _state = state;
    }

    /// <summary>Добавляет текст в контрольную сумму как строгий UTF-8 (без BOM).</summary>
    /// <param name="text">Очередной фрагмент текста; <see langword="null"/> недопустим.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="text"/> равен <see langword="null"/>.</exception>
    public void UpdateText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Update(StrictUtf8.GetBytes(text));
    }

    /// <summary>Добавляет один байт в контрольную сумму.</summary>
    /// <param name="value">Очередной байт.</param>
    public void UpdateByte(byte value)
        => _state = (_state >> 8) ^ SlicingTables[0][(int)((_state ^ value) & 0xFF)];

    /// <summary>Возвращает текущее значение CRC-32 (состояние после XOR с 0xFFFFFFFF).</summary>
    /// <returns>32-битная контрольная сумма.</returns>
    public uint GetValue() => _state ^ FinalXor;

    /// <summary>Считает CRC-32 по байтам за один вызов.</summary>
    /// <param name="data">Входные байты.</param>
    /// <returns>32-битная контрольная сумма.</returns>
    public static uint Compute(ReadOnlySpan<byte> data)
    {
        var crc = Create();
        crc.Update(data);
        return crc.GetValue();
    }

    /// <summary>Считает CRC-32 по байтам за один вызов.</summary>
    /// <param name="data">Входные байты; <see langword="null"/> недопустим.</param>
    /// <returns>32-битная контрольная сумма.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="data"/> равен <see langword="null"/>.</exception>
    public static uint Compute(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return Compute(data.AsSpan());
    }

    /// <summary>Считает CRC-32 по тексту в UTF-8 (культуронезависимо, без BOM).</summary>
    /// <param name="text">Текст; <see langword="null"/> недопустим.</param>
    /// <returns>32-битная контрольная сумма UTF-8 байтов.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="text"/> равен <see langword="null"/>.</exception>
    public static uint ComputeText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Compute(StrictUtf8.GetBytes(text));
    }

    /// <summary>Форматирует CRC-32 как 8 заглавных шестнадцатеричных цифр (00000000..FFFFFFFF).</summary>
    /// <param name="value">Значение контрольной суммы.</param>
    /// <returns>Строка фиксированной ширины, например <c>CBF43926</c>.</returns>
    public static string ToHex(uint value) => value.ToString("X8", CultureInfo.InvariantCulture);

    /// <summary>Создаёт таблицы slicing-by-8 из отражённого полинома.</summary>
    /// <returns>Массив из 8 таблиц по 256 записей.</returns>
    private static uint[][] CreateSlicingTables()
    {
        var tables = new uint[SliceCount][];
        tables[0] = new uint[TableSize];

        for (int i = 0; i < TableSize; i++)
        {
            uint value = (uint)i;
            for (int bit = 0; bit < 8; bit++)
            {
                value = (value & 1u) != 0
                    ? (value >> 1) ^ ReflectedPolynomial
                    : value >> 1;
            }

            tables[0][i] = value;
        }

        for (int slice = 1; slice < SliceCount; slice++)
        {
            tables[slice] = new uint[TableSize];
            for (int i = 0; i < TableSize; i++)
            {
                uint previous = tables[slice - 1][i];
                tables[slice][i] = (previous >> 8) ^ tables[0][(int)(previous & 0xFF)];
            }
        }

        return tables;
    }
}