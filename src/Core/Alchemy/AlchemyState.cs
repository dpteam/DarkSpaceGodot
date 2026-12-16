using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Рантайм-состояние алхимии: известные ресурсы, их стеки и изученные рецепты.
/// </summary>
/// <remarks>
/// <para>
/// Состояние — чистая модель без движка и сети: его можно тестировать, сериализовать через
/// <see cref="AlchemyJson"/> и передавать хосту. Списки ресурсов и рецептов хранятся в порядке
/// добавления, но запись в сейв сортирует их по строке, поэтому JSON детерминирован.
/// </para>
/// <para>
/// Повреждённые данные (неизвестные рецепты, стеки без ресурса, отрицательные количества,
/// несовпадение версий) отвергаются <see cref="AlchemyException"/> с кодом
/// <see cref="AlchemyErrorCode.InvalidSaveData"/>; частично применённое состояние не создаётся.
/// </para>
/// </remarks>
public sealed class AlchemyState
{
    private readonly List<ProceduralResource> _resources = [];
    private readonly Dictionary<string, int> _stacks = new(StringComparer.Ordinal);
    private readonly List<string> _knownRecipes = [];

    /// <summary>Версия контента, с которой создано состояние.</summary>
    public int ContentVersion { get; private set; } = AlchemySeeds.ContentVersion;

    /// <summary>Версия правил, с которой создано состояние.</summary>
    public int RulesetVersion { get; private set; } = AlchemySeeds.RulesetVersion;

    /// <summary>Известные ресурсы в порядке добавления.</summary>
    public IReadOnlyList<ProceduralResource> Resources => _resources;

    /// <summary>Стеки ресурсов по машинному идентификатору.</summary>
    public IReadOnlyDictionary<string, int> Stacks => _stacks;

    /// <summary>Изученные рецепты в порядке добавления.</summary>
    public IReadOnlyList<string> KnownRecipes => _knownRecipes;

    /// <summary>Создаёт пустое состояние.</summary>
    public static AlchemyState CreateEmpty() => new();

    /// <summary>Возвращает количество единиц ресурса в стеке (0 — ресурса нет).</summary>
    /// <param name="slug">Машинный идентификатор ресурса.</param>
    public int CountOf(string? slug)
    {
        if (string.IsNullOrEmpty(slug))
        {
            return 0;
        }

        return _stacks.TryGetValue(slug, out int count) ? count : 0;
    }

    /// <summary>Ищет известный ресурс по машинному идентификатору.</summary>
    /// <param name="slug">Машинный идентификатор.</param>
    public ProceduralResource? FindResource(string? slug)
    {
        if (string.IsNullOrEmpty(slug))
        {
            return null;
        }

        for (int i = 0; i < _resources.Count; i++)
        {
            if (string.Equals(_resources[i].Slug, slug, StringComparison.Ordinal))
            {
                return _resources[i];
            }
        }

        return null;
    }

    /// <summary>Проверяет, изучен ли рецепт.</summary>
    /// <param name="recipeId">Идентификатор рецепта.</param>
    public bool KnowsRecipe(string? recipeId)
    {
        if (string.IsNullOrEmpty(recipeId))
        {
            return false;
        }

        for (int i = 0; i < _knownRecipes.Count; i++)
        {
            if (string.Equals(_knownRecipes[i], recipeId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Добавляет ресурс в состояние или увеличивает его стек.
    /// </summary>
    /// <param name="resource">Ресурс.</param>
    /// <param name="count">Количество единиц (больше нуля).</param>
    /// <param name="error">Код ошибки при отказе.</param>
    /// <returns><see langword="true"/>, если состояние изменено.</returns>
    public bool TryAddResource(ProceduralResource? resource, int count, out AlchemyErrorCode error)
    {
        if (resource is null || string.IsNullOrWhiteSpace(resource.Slug))
        {
            error = AlchemyErrorCode.InvalidInput;
            return false;
        }

        if (count <= 0)
        {
            error = AlchemyErrorCode.InvalidAmount;
            return false;
        }

        ProceduralResource? existing = FindResource(resource.Slug);
        if (existing is not null)
        {
            if (existing.Id != resource.Id)
            {
                error = AlchemyErrorCode.DuplicateResource;
                return false;
            }

            int current = _stacks.TryGetValue(resource.Slug, out int stored) ? stored : 0;
            _stacks[resource.Slug] = ClampStack((long)current + count);
            error = AlchemyErrorCode.None;
            return true;
        }

        if (_resources.Count >= AlchemyLimits.MaxStateResources)
        {
            error = AlchemyErrorCode.ResourceLimit;
            return false;
        }

        _resources.Add(resource);
        _stacks[resource.Slug] = ClampStack(count);
        error = AlchemyErrorCode.None;
        return true;
    }

    /// <summary>
    /// Добавляет ресурс в состояние и бросает типизированное исключение при отказе.
    /// </summary>
    /// <param name="resource">Ресурс.</param>
    /// <param name="count">Количество единиц (больше нуля).</param>
    /// <exception cref="AlchemyException">Ресурс некорректен, достигнут лимит или id конфликтует.</exception>
    public void AddResource(ProceduralResource resource, int count = 1)
    {
        ArgumentNullException.ThrowIfNull(resource);
        if (TryAddResource(resource, count, out AlchemyErrorCode error))
        {
            return;
        }

        throw new AlchemyException(
            error,
            string.Create(CultureInfo.InvariantCulture, $"Не удалось добавить ресурс {resource.Slug}: {error}."));
    }

    /// <summary>Списывает единицы ресурса из стека.</summary>
    /// <param name="slug">Машинный идентификатор.</param>
    /// <param name="count">Количество (больше нуля).</param>
    /// <returns><see langword="true"/>, если списание выполнено.</returns>
    public bool TryConsume(string? slug, int count)
    {
        if (count <= 0 || string.IsNullOrEmpty(slug))
        {
            return false;
        }

        if (!_stacks.TryGetValue(slug, out int current) || current < count)
        {
            return false;
        }

        int remaining = current - count;
        if (remaining == 0)
        {
            _stacks.Remove(slug);
        }
        else
        {
            _stacks[slug] = remaining;
        }

        return true;
    }

    /// <summary>Добавляет рецепт в список изученных (идемпотентно).</summary>
    /// <param name="recipeId">Идентификатор рецепта из <see cref="AlchemyRecipeCatalog"/>.</param>
    /// <returns><see langword="false"/>, если рецепт неизвестен каталогу.</returns>
    public bool TryLearnRecipe(string? recipeId)
    {
        if (string.IsNullOrWhiteSpace(recipeId) || AlchemyRecipeCatalog.FindById(recipeId) is null)
        {
            return false;
        }

        if (!KnowsRecipe(recipeId))
        {
            _knownRecipes.Add(recipeId);
        }

        return true;
    }

    /// <summary>Очищает состояние, сохраняя версии контента и правил.</summary>
    public void Clear()
    {
        _resources.Clear();
        _stacks.Clear();
        _knownRecipes.Clear();
    }

    /// <summary>Создаёт сохраняемую модель состояния (списки отсортированы).</summary>
    public AlchemySaveState ToSaveState()
    {
        var resources = new List<AlchemyResourceSave>(_resources.Count);
        for (int i = 0; i < _resources.Count; i++)
        {
            resources.Add(AlchemyJson.ResourceToSave(_resources[i]));
        }

        resources.Sort(static (left, right) => string.CompareOrdinal(left.Slug, right.Slug));
        var stacks = new List<AlchemyStackSave>(_stacks.Count);
        foreach (KeyValuePair<string, int> pair in _stacks)
        {
            stacks.Add(new AlchemyStackSave { Slug = pair.Key, Count = pair.Value });
        }

        stacks.Sort(static (left, right) => string.CompareOrdinal(left.Slug, right.Slug));
        var recipes = new List<string>(_knownRecipes);
        recipes.Sort(StringComparer.Ordinal);

        return new AlchemySaveState
        {
            SchemaVersion = AlchemyJson.CurrentSchemaVersion,
            ContentVersion = ContentVersion,
            RulesetVersion = RulesetVersion,
            Resources = resources,
            Stacks = stacks,
            KnownRecipes = recipes,
        };
    }

    /// <summary>
    /// Восстанавливает состояние из сохраняемой модели со строгой проверкой данных.
    /// </summary>
    /// <param name="save">Сохраняемая модель.</param>
    /// <exception cref="AlchemyException">Данные повреждены, несовместимы или противоречивы.</exception>
    public static AlchemyState FromSaveState(AlchemySaveState? save)
    {
        if (save is null)
        {
            throw new AlchemyException(AlchemyErrorCode.InvalidSaveData, "Пустое состояние алхимии.");
        }

        if (save.SchemaVersion != AlchemyJson.CurrentSchemaVersion)
        {
            throw new AlchemyException(
                AlchemyErrorCode.InvalidSaveData,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы алхимии: {save.SchemaVersion}."));
        }

        if (save.ContentVersion != AlchemySeeds.ContentVersion
            || save.RulesetVersion != AlchemySeeds.RulesetVersion)
        {
            throw new AlchemyException(
                AlchemyErrorCode.InvalidSaveData,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимые версии контента/правил алхимии: {save.ContentVersion}/{save.RulesetVersion}."));
        }

        if (save.Resources is null || save.Resources.Count > AlchemyLimits.MaxStateResources)
        {
            throw new AlchemyException(AlchemyErrorCode.InvalidSaveData, "Некорректный список ресурсов алхимии.");
        }

        if (save.Stacks is null)
        {
            throw new AlchemyException(AlchemyErrorCode.InvalidSaveData, "Отсутствует список стеков алхимии.");
        }

        if (save.KnownRecipes is null)
        {
            throw new AlchemyException(AlchemyErrorCode.InvalidSaveData, "Отсутствует список рецептов алхимии.");
        }

        var state = new AlchemyState();
        var slugs = new HashSet<string>(StringComparer.Ordinal);
        var resources = new List<ProceduralResource>(save.Resources.Count);
        for (int i = 0; i < save.Resources.Count; i++)
        {
            AlchemyResourceSave? saved = save.Resources[i];
            if (saved is null)
            {
                throw new AlchemyException(AlchemyErrorCode.InvalidSaveData, "Пустая запись ресурса алхимии.");
            }

            ProceduralResource resource;
            try
            {
                resource = AlchemyJson.ResourceFromSave(saved);
            }
            catch (InvalidDataException ex)
            {
                throw new AlchemyException(AlchemyErrorCode.InvalidSaveData, ex.Message, ex);
            }
            catch (ArgumentException ex)
            {
                throw new AlchemyException(AlchemyErrorCode.InvalidSaveData, ex.Message, ex);
            }

            if (!slugs.Add(resource.Slug))
            {
                throw new AlchemyException(
                    AlchemyErrorCode.InvalidSaveData,
                    string.Create(CultureInfo.InvariantCulture, $"Дублирующийся ресурс алхимии: {resource.Slug}."));
            }

            resources.Add(resource);
        }

        resources.Sort(static (left, right) => string.CompareOrdinal(left.Slug, right.Slug));
        state._resources.AddRange(resources);

        var stackSlugs = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < save.Stacks.Count; i++)
        {
            AlchemyStackSave? stack = save.Stacks[i];
            if (stack is null || string.IsNullOrWhiteSpace(stack.Slug))
            {
                throw new AlchemyException(AlchemyErrorCode.InvalidSaveData, "Пустой стек ресурса алхимии.");
            }

            if (!slugs.Contains(stack.Slug))
            {
                throw new AlchemyException(
                    AlchemyErrorCode.InvalidSaveData,
                    string.Create(CultureInfo.InvariantCulture, $"Стек ссылается на неизвестный ресурс: {stack.Slug}."));
            }

            if (stack.Count <= 0 || stack.Count > AlchemyLimits.MaxStack)
            {
                throw new AlchemyException(
                    AlchemyErrorCode.InvalidSaveData,
                    string.Create(CultureInfo.InvariantCulture, $"Некорректное количество в стеке {stack.Slug}."));
            }

            if (!stackSlugs.Add(stack.Slug))
            {
                throw new AlchemyException(
                    AlchemyErrorCode.InvalidSaveData,
                    string.Create(CultureInfo.InvariantCulture, $"Дублирующийся стек алхимии: {stack.Slug}."));
            }

            state._stacks[stack.Slug] = stack.Count;
        }

        for (int i = 0; i < save.KnownRecipes.Count; i++)
        {
            string? recipeId = save.KnownRecipes[i];
            if (string.IsNullOrWhiteSpace(recipeId) || AlchemyRecipeCatalog.FindById(recipeId) is null)
            {
                throw new AlchemyException(
                    AlchemyErrorCode.InvalidSaveData,
                    string.Create(CultureInfo.InvariantCulture, $"Неизвестный рецепт в сохранении: {recipeId}."));
            }

            if (!state.KnowsRecipe(recipeId))
            {
                state._knownRecipes.Add(recipeId);
            }
        }

        return state;
    }

    private static int ClampStack(long count)
        => (int)Math.Clamp(count, 1, AlchemyLimits.MaxStack);
}