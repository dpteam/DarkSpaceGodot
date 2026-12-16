using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Bases;

/// <summary>
/// Детерминированный реестр баз игрока/кооператива: хранит базы по ключу площадки.
/// </summary>
/// <remarks>
/// Реестр не зависит от сети и снимка мира; ключ — <see cref="BaseSite.SiteKey"/>. Порядок
/// <see cref="All"/> и <see cref="CaptureSaves"/> детерминирован (по возрастанию ключа площадки).
/// </remarks>
public sealed class BaseRegistry
{
    private readonly Dictionary<ulong, BaseState> _bases = new();

    /// <summary>Количество зарегистрированных баз.</summary>
    public int Count => _bases.Count;

    /// <summary>Все базы в порядке возрастания ключа площадки.</summary>
    public IReadOnlyList<BaseState> All
    {
        get
        {
            var list = new List<BaseState>(_bases.Count);
            foreach (KeyValuePair<ulong, BaseState> pair in _bases)
            {
                list.Add(pair.Value);
            }

            list.Sort(static (left, right) => left.Site.SiteKey.CompareTo(right.Site.SiteKey));
            return list;
        }
    }

    /// <summary>Регистрирует базу; повторная регистрация на той же площадке отклоняется.</summary>
    /// <param name="state">Состояние базы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public BaseResult Register(BaseState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ulong key = state.Site.SiteKey;
        if (_bases.ContainsKey(key))
        {
            return BaseResult.Fail(BaseErrorCode.BaseExists, BaseMessages.BaseExists(key));
        }

        _bases[key] = state;
        return BaseResult.Ok();
    }

    /// <summary>Пытается получить базу по ключу площадки.</summary>
    /// <param name="siteKey">Ключ площадки.</param>
    /// <param name="state">Найденная база или <see langword="null"/>.</param>
    public bool TryGet(ulong siteKey, out BaseState? state)
    {
        if (_bases.TryGetValue(siteKey, out BaseState? found))
        {
            state = found;
            return true;
        }

        state = null;
        return false;
    }

    /// <summary>Пытается получить базу по площадке.</summary>
    /// <param name="site">Площадка.</param>
    /// <param name="state">Найденная база или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="site"/> равен <see langword="null"/>.</exception>
    public bool TryGetBySite(BaseSite site, out BaseState? state)
    {
        ArgumentNullException.ThrowIfNull(site);
        return TryGet(site.SiteKey, out state);
    }

    /// <summary>Удаляет базу из реестра по ключу площадки.</summary>
    /// <param name="siteKey">Ключ площадки.</param>
    /// <returns><see langword="true"/>, если база была удалена.</returns>
    public bool Remove(ulong siteKey) => _bases.Remove(siteKey);

    /// <summary>Создаёт DTO сохранения всех баз в детерминированном порядке.</summary>
    public List<BaseSaveState> CaptureSaves()
    {
        IReadOnlyList<BaseState> all = All;
        var saves = new List<BaseSaveState>(all.Count);
        for (int i = 0; i < all.Count; i++)
        {
            saves.Add(BaseSystem.CaptureSave(all[i]));
        }

        return saves;
    }
}
