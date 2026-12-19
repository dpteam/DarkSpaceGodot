using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Population;

/// <summary>Измерение фильтра списка населения в UI.</summary>
public enum PopulationFilterDimension
{
    /// <summary>Без фильтра (все).</summary>
    All = 0,

    /// <summary>По расе.</summary>
    Race = 1,

    /// <summary>По кварталу.</summary>
    District = 2,

    /// <summary>По роли/профессии.</summary>
    Role = 3,

    /// <summary>По этажу/палубе.</summary>
    Floor = 4,
}

/// <summary>Вариант значения фильтра с числом подходящих NPC.</summary>
public sealed class PopulationRosterFilterOption
{
    internal PopulationRosterFilterOption(PopulationFilterDimension dimension, int key, string label, int count)
    {
        Dimension = dimension;
        Key = key;
        Label = label;
        Count = count;
    }

    /// <summary>Измерение фильтра.</summary>
    public PopulationFilterDimension Dimension { get; }

    /// <summary>Ключ значения (для All = −1; раса/роль — enum; квартал/этаж — id).</summary>
    public int Key { get; }

    /// <summary>Подпись для UI.</summary>
    public string Label { get; }

    /// <summary>Сколько NPC подходит под значение.</summary>
    public int Count { get; }
}

/// <summary>
/// Чистая модель списка/фильтров/выбора населения для UI-панели (без Godot).
/// </summary>
/// <remarks>
/// Используется <c>PopulationRosterPanel</c> и тестами: хранит ограниченный список участников,
/// поддерживает фильтры по расе/кварталу/роли/этажу, циклическое переключение измерений и
/// значений, выбор и прокрутку. Не меняет мир и не использует системные API.
/// </remarks>
public sealed class PopulationRosterModel
{
    private static readonly IReadOnlyList<PopulationCellAggregate> EmptyAggregates = Array.Empty<PopulationCellAggregate>();

    private readonly List<NpcPopulationMember> _selectedView = new();
    private int _filterKey = -1;
    private int _selectedIndex;

    /// <summary>Создаёт модель по готовому списку участников.</summary>
    /// <param name="plan">План населения.</param>
    /// <param name="members">Участники (будут отсортированы по слоту).</param>
    /// <param name="aggregates">LOD-агрегаты всех ячеек (необязательно; для честных итогов по жителям).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> или <paramref name="members"/> равны <see langword="null"/>.</exception>
    public PopulationRosterModel(
        PopulationPlan plan,
        IReadOnlyList<NpcPopulationMember> members,
        IReadOnlyList<PopulationCellAggregate>? aggregates = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(members);
        Plan = plan;
        Aggregates = aggregates ?? EmptyAggregates;
        var all = new List<NpcPopulationMember>(members.Count);
        for (int i = 0; i < members.Count; i++)
        {
            if (members[i] is not null)
            {
                all.Add(members[i]);
            }
        }

        all.Sort((a, b) => a.Slot.CompareTo(b.Slot));
        AllMembers = all.AsReadOnly();
        FilterDimension = PopulationFilterDimension.All;
        ApplyFilter();
    }

    /// <summary>Создаёт модель, детерминированно сгенерировав первых <paramref name="maxMembers"/> участников плана.</summary>
    /// <param name="plan">План населения.</param>
    /// <param name="maxMembers">Сколько слотов показать (≤ 0 — все слоты плана, максимум 96).</param>
    public static PopulationRosterModel ForPlan(PopulationPlan plan, int maxMembers = -1)
    {
        ArgumentNullException.ThrowIfNull(plan);
        int cap = plan.SlotCount <= 0 ? 0 : Math.Min(plan.SlotCount, maxMembers <= 0 ? Math.Min(96, plan.SlotCount) : Math.Min(96, maxMembers));
        var members = new List<NpcPopulationMember>(cap);
        for (int slot = 0; slot < cap; slot++)
        {
            members.Add(PopulationMemberGenerator.Generate(plan, slot));
        }

        IReadOnlyList<PopulationCellAggregate> aggregates = new PopulationPlanner(plan).BuildAggregates();
        return new PopulationRosterModel(plan, members, aggregates);
    }

    /// <summary>План населения.</summary>
    public PopulationPlan Plan { get; }

    /// <summary>LOD-агрегаты ячеек: полный состав места (тысячи жителей) без объектов NPC.</summary>
    public IReadOnlyList<PopulationCellAggregate> Aggregates { get; }

    /// <summary>Сколько жителей всего в месте (план), а не только в списке.</summary>
    public int ResidentCount => Plan.ResidentCount;

    /// <summary>Сколько участников реально сгенерировано для списка.</summary>
    public int ListedCount => AllMembers.Count;

    /// <summary>Подпись охвата для UI: «96 из 18 374 жителей · остальное — LOD-агрегаты».</summary>
    public string CoverageText
    {
        get
        {
            string listed = ListedCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string residents = ResidentCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return ListedCount >= ResidentCount
                ? listed + " жителей (полный состав)"
                : listed + " из " + residents + " жителей · остальное — LOD-агрегаты";
        }
    }

    /// <summary>Агрегат квартала по id (LOD-состав вдали) или <see langword="null"/>.</summary>
    /// <param name="districtId">Идентификатор квартала.</param>
    public PopulationCellAggregate? AggregateForDistrict(int districtId)
    {
        for (int i = 0; i < Aggregates.Count; i++)
        {
            if (Aggregates[i].DistrictId == districtId)
            {
                return Aggregates[i];
            }
        }

        return null;
    }

    /// <summary>Все участники модели (отсортированы по слоту).</summary>
    public IReadOnlyList<NpcPopulationMember> AllMembers { get; }

    /// <summary>Текущее измерение фильтра.</summary>
    public PopulationFilterDimension FilterDimension { get; private set; }

    /// <summary>Ключ текущего значения фильтра (−1 для «все»).</summary>
    public int FilterKey => _filterKey;

    /// <summary>Подпись текущего фильтра для шапки UI.</summary>
    public string FilterLabel
    {
        get
        {
            if (FilterDimension == PopulationFilterDimension.All)
            {
                return "все";
            }

            IReadOnlyList<PopulationRosterFilterOption> options = OptionsFor(FilterDimension);
            for (int i = 0; i < options.Count; i++)
            {
                if (options[i].Key == _filterKey)
                {
                    return options[i].Label;
                }
            }

            return "все";
        }
    }

    /// <summary>Отфильтрованный список участников.</summary>
    public IReadOnlyList<NpcPopulationMember> VisibleMembers => _selectedView;

    /// <summary>Число участников после фильтра.</summary>
    public int VisibleCount => _selectedView.Count;

    /// <summary>Индекс выбранного участника в <see cref="VisibleMembers"/>.</summary>
    public int SelectedIndex => _selectedIndex;

    /// <summary>Выбранный участник или <see langword="null"/>, если список пуст.</summary>
    public NpcPopulationMember? SelectedMember
        => _selectedView.Count == 0 ? null : _selectedView[Math.Clamp(_selectedIndex, 0, _selectedView.Count - 1)];

    /// <summary>Возвращает варианты фильтра для измерения (без дублей, в стабильном порядке).</summary>
    /// <param name="dimension">Измерение фильтра.</param>
    public IReadOnlyList<PopulationRosterFilterOption> OptionsFor(PopulationFilterDimension dimension)
    {
        var result = new List<PopulationRosterFilterOption>();
        if (dimension == PopulationFilterDimension.All)
        {
            result.Add(new PopulationRosterFilterOption(PopulationFilterDimension.All, -1, "все", AllMembers.Count));
            return result.AsReadOnly();
        }

        if (dimension == PopulationFilterDimension.Race)
        {
            for (int r = 0; r < 8; r++)
            {
                RaceArchetypeValue? found = null;
                int count = 0;
                for (int i = 0; i < AllMembers.Count; i++)
                {
                    if ((int)AllMembers[i].RaceArchetype == r)
                    {
                        count++;
                        found ??= new RaceArchetypeValue(AllMembers[i].RaceArchetype, AllMembers[i].RaceLabel);
                    }
                }

                if (found is not null && count > 0)
                {
                    result.Add(new PopulationRosterFilterOption(dimension, r, found.Value.Label, count));
                }
            }

            return result.AsReadOnly();
        }

        if (dimension == PopulationFilterDimension.District)
        {
            for (int d = 0; d < Plan.Districts.Count; d++)
            {
                PopulationDistrict district = Plan.Districts[d];
                int count = 0;
                for (int i = 0; i < AllMembers.Count; i++)
                {
                    if (AllMembers[i].DistrictId == district.Id)
                    {
                        count++;
                    }
                }

                if (count > 0)
                {
                    result.Add(new PopulationRosterFilterOption(dimension, district.Id, district.Name, count));
                }
            }

            return result.AsReadOnly();
        }

        if (dimension == PopulationFilterDimension.Role)
        {
            for (int role = 0; role < 14; role++)
            {
                string label = string.Empty;
                int count = 0;
                for (int i = 0; i < AllMembers.Count; i++)
                {
                    if ((int)AllMembers[i].Archetype == role)
                    {
                        count++;
                        if (label.Length == 0)
                        {
                            label = AllMembers[i].Profession;
                        }
                    }
                }

                if (count > 0)
                {
                    result.Add(new PopulationRosterFilterOption(dimension, role, label, count));
                }
            }

            return result.AsReadOnly();
        }

        int maxFloor = Math.Max(1, Plan.FloorCount);
        for (int floor = 0; floor < maxFloor; floor++)
        {
            int count = 0;
            for (int i = 0; i < AllMembers.Count; i++)
            {
                if (AllMembers[i].Floor == floor)
                {
                    count++;
                }
            }

            if (count > 0)
            {
                result.Add(new PopulationRosterFilterOption(dimension, floor, "этаж " + (floor + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), count));
            }
        }

        return result.AsReadOnly();
    }

    /// <summary>Устанавливает фильтр по измерению и ключу; ключ −1 или отсутствующий сбрасывает фильтр.</summary>
    /// <param name="dimension">Измерение.</param>
    /// <param name="key">Ключ значения.</param>
    public void SetFilter(PopulationFilterDimension dimension, int key)
    {
        FilterDimension = dimension;
        _filterKey = dimension == PopulationFilterDimension.All ? -1 : key;
        ApplyFilter();
    }

    /// <summary>Сбрасывает фильтр в «все».</summary>
    public void ResetFilter()
    {
        FilterDimension = PopulationFilterDimension.All;
        _filterKey = -1;
        ApplyFilter();
    }

    /// <summary>Переключает измерение фильтра по кругу (All → Race → District → Role → Floor → All).</summary>
    /// <param name="step">Шаг (+1 вперёд, −1 назад).</param>
    public void CycleDimension(int step)
    {
        int count = 5;
        int current = (int)FilterDimension;
        int next = ((current + (step >= 0 ? 1 : -1)) % count + count) % count;
        FilterDimension = (PopulationFilterDimension)next;
        _filterKey = -1;
        ApplyFilter();
    }

    /// <summary>Переключает значение текущего измерения по кругу (включая «все»).</summary>
    /// <param name="step">Шаг (+1 вперёд, −1 назад).</param>
    public void CycleFilterValue(int step)
    {
        if (FilterDimension == PopulationFilterDimension.All)
        {
            return;
        }

        IReadOnlyList<PopulationRosterFilterOption> options = OptionsFor(FilterDimension);
        if (options.Count == 0)
        {
            _filterKey = -1;
            ApplyFilter();
            return;
        }

        var keys = new List<int>(options.Count + 1) { -1 };
        for (int i = 0; i < options.Count; i++)
        {
            keys.Add(options[i].Key);
        }

        int index = keys.IndexOf(_filterKey);
        if (index < 0)
        {
            index = 0;
        }

        int next = ((index + (step >= 0 ? 1 : -1)) % keys.Count + keys.Count) % keys.Count;
        _filterKey = keys[next];
        ApplyFilter();
    }

    /// <summary>Выбирает участника по индексу в отфильтрованном списке.</summary>
    /// <param name="index">Индекс (клампится).</param>
    public void Select(int index)
    {
        if (_selectedView.Count == 0)
        {
            _selectedIndex = 0;
            return;
        }

        _selectedIndex = Math.Clamp(index, 0, _selectedView.Count - 1);
    }

    /// <summary>Переводит выбор на следующего участника (по кругу).</summary>
    public void SelectNext()
    {
        if (_selectedView.Count == 0)
        {
            return;
        }

        _selectedIndex = (_selectedIndex + 1) % _selectedView.Count;
    }

    /// <summary>Переводит выбор на предыдущего участника (по кругу).</summary>
    public void SelectPrevious()
    {
        if (_selectedView.Count == 0)
        {
            return;
        }

        _selectedIndex = (_selectedIndex - 1 + _selectedView.Count) % _selectedView.Count;
    }

    /// <summary>Движение выбора на заданный шаг (клампится по краям, без перехода по кругу).</summary>
    /// <param name="delta">Шаг выбора.</param>
    public void MoveSelection(int delta)
    {
        if (_selectedView.Count == 0)
        {
            return;
        }

        _selectedIndex = Math.Clamp(_selectedIndex + delta, 0, _selectedView.Count - 1);
    }

    /// <summary>Корректирует прокрутку, чтобы выбранный элемент был виден в окне заданного размера.</summary>
    /// <param name="scrollTop">Текущая верхняя позиция окна.</param>
    /// <param name="windowSize">Число видимых строк.</param>
    public int EnsureVisible(int scrollTop, int windowSize)
    {
        int safeWindow = Math.Max(1, windowSize);
        int maxTop = Math.Max(0, _selectedView.Count - safeWindow);
        int top = Math.Clamp(scrollTop, 0, maxTop);
        if (_selectedIndex < top)
        {
            top = _selectedIndex;
        }
        else if (_selectedIndex >= top + safeWindow)
        {
            top = _selectedIndex - safeWindow + 1;
        }

        return Math.Clamp(top, 0, maxTop);
    }

    private void ApplyFilter()
    {
        _selectedView.Clear();
        for (int i = 0; i < AllMembers.Count; i++)
        {
            NpcPopulationMember member = AllMembers[i];
            bool match = FilterDimension switch
            {
                PopulationFilterDimension.Race => _filterKey < 0 || (int)member.RaceArchetype == _filterKey,
                PopulationFilterDimension.District => _filterKey < 0 || member.DistrictId == _filterKey,
                PopulationFilterDimension.Role => _filterKey < 0 || (int)member.Archetype == _filterKey,
                PopulationFilterDimension.Floor => _filterKey < 0 || member.Floor == _filterKey,
                _ => true,
            };
            if (match)
            {
                _selectedView.Add(member);
            }
        }

        if (_selectedView.Count == 0)
        {
            _selectedIndex = 0;
        }
        else if (_selectedIndex >= _selectedView.Count)
        {
            _selectedIndex = _selectedView.Count - 1;
        }
    }

    private readonly struct RaceArchetypeValue
    {
        public RaceArchetypeValue(RaceArchetype archetype, string label)
        {
            Archetype = archetype;
            Label = label;
        }

        public RaceArchetype Archetype { get; }

        public string Label { get; }
    }
}
