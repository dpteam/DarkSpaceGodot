using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace DarkSpace.Core.Economy.Currencies;

/// <summary>Детерминированные SHA-256 хеши для журналов кошельков и реестра Архикоина.</summary>
/// <remarks>
/// Хеш считается только по канонической строке из полей операции в инвариантной культуре:
/// платформенные хеш-функции строк и системное время не используются.
/// </remarks>
public static class CurrencyHash
{
    /// <summary>Нулевой хеш предыдущей записи (начало цепи).</summary>
    public const string ZeroHash = "0000000000000000000000000000000000000000000000000000000000000000";

    /// <summary>Возвращает SHA-256 строки в нижнем регистре hex (64 символа).</summary>
    /// <param name="text">Канонический текст.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="text"/> равен <see langword="null"/>.</exception>
    public static string Sha256Hex(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        byte[] digest = SHA256.HashData(bytes);
        return Convert.ToHexString(digest).ToLowerInvariant();
    }

    /// <summary>Проверяет, что строка является 64-символьным hex-хешем в нижнем регистре.</summary>
    /// <param name="hash">Проверяемая строка.</param>
    public static bool IsHexHash(string? hash)
    {
        if (hash is null || hash.Length != 64)
        {
            return false;
        }

        for (int i = 0; i < hash.Length; i++)
        {
            char c = hash[i];
            bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
            if (!ok)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Каноническая строка записи журнала кошелька (все поля, влияющие на баланс).</summary>
    /// <param name="entry">Запись журнала.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="entry"/> равен <see langword="null"/>.</exception>
    public static string WalletEntryPayload(WalletLedgerEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"wallet-entry|{entry.Sequence}|{entry.EpochDay}|{(int)entry.Kind}|{entry.Currency}|{entry.AmountMinor}|"
            + $"{entry.CounterCurrency}|{entry.CounterAmountMinor}|{entry.FeeMinor}|{CurrencyMath.FormatRate(entry.Rate)}|"
            + $"{entry.PeerWalletId}|{entry.Memo}|{entry.PreviousHash}");
    }

    /// <summary>Вычисляет хеш записи журнала кошелька.</summary>
    /// <param name="entry">Запись журнала.</param>
    public static string ComputeWalletEntryHash(WalletLedgerEntry entry)
        => Sha256Hex(WalletEntryPayload(entry));

    /// <summary>Каноническая строка заголовка транзакции Архикоина.</summary>
    /// <param name="kind">Вид транзакции.</param>
    /// <param name="from">Адрес отправителя.</param>
    /// <param name="to">Адрес получателя.</param>
    /// <param name="amountMinor">Сумма.</param>
    /// <param name="feeMinor">Комиссия.</param>
    /// <param name="nonce">Номер транзакции отправителя.</param>
    /// <param name="tick">Тик/день подачи.</param>
    /// <param name="memo">Примечание.</param>
    public static string TransactionPayload(
        ArchicoinTransactionKind kind,
        string from,
        string to,
        long amountMinor,
        long feeMinor,
        long nonce,
        long tick,
        string memo)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"archi-tx|{(int)kind}|{from}|{to}|{amountMinor}|{feeMinor}|{nonce}|{tick}|{memo}");

    /// <summary>Каноническая строка заголовка блока Архикоина.</summary>
    /// <param name="block">Блок.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="block"/> равен <see langword="null"/>.</exception>
    public static string BlockPayload(ArchicoinBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        var builder = new StringBuilder();
        builder.Append("archi-block|");
        builder.Append(block.Index.ToString(CultureInfo.InvariantCulture));
        builder.Append('|');
        builder.Append(block.Tick.ToString(CultureInfo.InvariantCulture));
        builder.Append('|');
        builder.Append(block.PreviousHash ?? string.Empty);
        builder.Append('|');
        builder.Append(block.Miner ?? string.Empty);
        builder.Append('|');
        builder.Append(block.Nonce.ToString(CultureInfo.InvariantCulture));
        builder.Append('|');
        builder.Append(block.DifficultyBits.ToString(CultureInfo.InvariantCulture));
        builder.Append('|');
        builder.Append(block.RewardMinor.ToString(CultureInfo.InvariantCulture));
        builder.Append('|');
        builder.Append(block.FeesMinor.ToString(CultureInfo.InvariantCulture));
        builder.Append('|');
        int count = block.Transactions?.Count ?? 0;
        builder.Append(count.ToString(CultureInfo.InvariantCulture));
        for (int i = 0; i < count; i++)
        {
            builder.Append('|');
            builder.Append(block.Transactions![i]?.Id ?? string.Empty);
        }

        return builder.ToString();
    }

    /// <summary>Вычисляет хеш блока Архикоина.</summary>
    /// <param name="block">Блок.</param>
    public static string ComputeBlockHash(ArchicoinBlock block)
        => Sha256Hex(BlockPayload(block));

    /// <summary>Проверяет, что hex-хеш удовлетворяет сложности <paramref name="difficultyBits"/> ведущих нулевых бит.</summary>
    /// <param name="hexHash">Хеш блока (64 hex-символа).</param>
    /// <param name="difficultyBits">Число ведущих нулевых бит (0..256).</param>
    public static bool MeetsDifficulty(string hexHash, int difficultyBits)
    {
        if (string.IsNullOrEmpty(hexHash) || difficultyBits <= 0)
        {
            return true;
        }

        if (difficultyBits > 256)
        {
            return false;
        }

        int fullNibbles = difficultyBits / 4;
        int remainingBits = difficultyBits % 4;
        if (hexHash.Length < fullNibbles + (remainingBits > 0 ? 1 : 0))
        {
            return false;
        }

        for (int i = 0; i < fullNibbles; i++)
        {
            if (hexHash[i] != '0')
            {
                return false;
            }
        }

        if (remainingBits > 0)
        {
            int nibble = HexValue(hexHash[fullNibbles]);
            if (nibble < 0 || nibble >= (1 << (4 - remainingBits)))
            {
                return false;
            }
        }

        return true;
    }

    private static int HexValue(char c)
    {
        if (c >= '0' && c <= '9')
        {
            return c - '0';
        }

        if (c >= 'a' && c <= 'f')
        {
            return c - 'a' + 10;
        }

        return -1;
    }
}
