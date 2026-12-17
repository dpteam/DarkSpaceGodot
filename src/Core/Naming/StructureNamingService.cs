using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Naming;

/// <summary>
/// Фасад именования построек для мира: мировой сид, реестр занятых имён и детерминированные превью.
/// </summary>
/// <remarks>
/// Сервис не хранит состояние мира и не зависит от движка. При стриминге сущности достаточно
/// вызвать <see cref="NameFor(StructureKind, string)"/>: первое обращение закрепит имя в реестре,
/// повторные вернут то же имя. Реестр сериализуется в JSON schema 1 через
/// <see cref="StructureNameRegistry.ToJson"/>.
/// </remarks>
public sealed class StructureNamingService
{
    /// <summary>Создаёт сервис для мирового сида и, при необходимости, существующего реестра.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="registry">
    /// Реестр с тем же мировым сидом или <see langword="null"/>, чтобы создать пустой реестр.
    /// </param>
    /// <exception cref="ArgumentException">Если мировой сид реестра не совпадает с <paramref name="worldSeed"/>.</exception>
    public StructureNamingService(ulong worldSeed, StructureNameRegistry? registry = null)
    {
        if (registry is not null && registry.WorldSeed != worldSeed)
        {
            throw new ArgumentException("Мировой сид реестра названий не совпадает с сидом сервиса.", nameof(registry));
        }

        WorldSeed = worldSeed;
        Registry = registry ?? new StructureNameRegistry(worldSeed);
    }

    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Реестр занятых имён и закреплённых сущностей.</summary>
    public StructureNameRegistry Registry { get; }

    /// <summary>Возвращает закреплённое имя сущности или подбирает и регистрирует новое.</summary>
    /// <param name="kind">Вид постройки.</param>
    /// <param name="entityId">Идентификатор сущности.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="entityId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если идентификатор пуст или слишком длинный.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если вид неизвестен.</exception>
    /// <exception cref="InvalidOperationException">Если реестр заполнен.</exception>
    public StructureName NameFor(StructureKind kind, string entityId)
        => StructureNameGenerator.GenerateUnique(WorldSeed, kind, entityId, Registry);

    /// <summary>Возвращает закреплённое имя сущности с числовым идентификатором.</summary>
    /// <param name="kind">Вид постройки.</param>
    /// <param name="entityId">Числовой идентификатор сущности.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если вид неизвестен.</exception>
    /// <exception cref="InvalidOperationException">Если реестр заполнен.</exception>
    public StructureName NameFor(StructureKind kind, ulong entityId)
        => StructureNameGenerator.GenerateUnique(WorldSeed, kind, entityId, Registry);

    /// <summary>Возвращает детерминированное превью названий без изменения реестра.</summary>
    /// <param name="kindFilter">Вид постройки или <see langword="null"/> для всех видов.</param>
    /// <param name="count">Число строк (1..<see cref="StructureNamingLimits.MaxPreviewCount"/>).</param>
    /// <param name="page">Номер страницы (с нуля).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если параметры вне допустимых границ.</exception>
    public IReadOnlyList<StructureNamePreview> Preview(StructureKind? kindFilter, int count, int page = 0)
        => StructureNameGenerator.Query(WorldSeed, kindFilter, count, page);
}
