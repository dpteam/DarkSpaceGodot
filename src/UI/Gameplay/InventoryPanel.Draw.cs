using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using DarkSpace.UI.Input;
using Godot;
using static DarkSpace.UI.Gameplay.RunUiFormat;

namespace DarkSpace.UI.Gameplay;

// Координаты заданы в логических пикселях 640×480. Рисование и попадания используют одни и те же прямоугольники.
public partial class InventoryPanel
{
    private static readonly string[] TabTitles = ["РЮКЗАК", "ТРЮМ", "ФАБРИКАТОР"];
    private static readonly Color Cell = new(0.044f, 0.081f, 0.115f);
    private static readonly Color Hover = new(0.08f, 0.18f, 0.22f);
    private static readonly Rect2 CloseRect = new(520, 18, 90, 24);
    private static readonly Rect2 PrimaryRect = new(290, 277, 151, 26);
    private static readonly Rect2 SecondaryRect = new(448, 277, 151, 26);
    private static readonly Rect2 SaleRect = new(290, 247, 151, 25);
    private static readonly Rect2 QuantityRect = new(448, 247, 151, 25);

    private const int DetailX = 290;
    private const int DetailWidth = 309;
    private const int GridWidth = 240;
    private const int CardGap = 4;
    private const float WarningLevel = 0.2f;
    private static bool Pad => PromptFormatter.IsGamepad(Controls.HintDevice);
    private static string TransferKey => Pad ? Controls.Prompt(InputAction.ComputerStop) : "[T]";
    private static string QuantityKey => Pad ? Controls.Prompt(InputAction.FlightChat) : "[Q]";
    private static string ConfirmKey => Controls.Prompt(InputAction.UiConfirm);

    private static Rect2 TabRect(int tab) => new(30 + 195 * tab, 82, 190, 27);
    private static Rect2 QuickRect(int index) => new(30 + 146 * index, 343, 142, 40);

    private Rect2 SlotRect(int index)
    {
        int cell = index - FirstVisible;
        if (_page == Page.Workshop)
        {
            int row = 196 / RecipeCatalog.All.Count;
            return new Rect2(30, 120 + cell * row, GridWidth - CardGap, row - 3);
        }

        int width = GridWidth / Columns;
        int height = Columns == BackpackColumns ? 56 : 42;
        return new Rect2(30 + cell % Columns * width, 148 + cell / Columns * height,
            width - CardGap, height - CardGap);
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (_snapshot is not { } snapshot)
        {
            return;
        }

        DrawRect(new Rect2(Vector2.Zero, Size), Backdrop);
        var panel = new Rect2(16, 8, 608, 464);
        DrawRect(panel, PanelBg);
        DrawRect(panel, Green, false, 1);
        DrawRect(panel.Grow(-3), DimBorder, false, 1);
        DrawStatus(snapshot);
        for (int i = 0; i < TabTitles.Length; i++)
        {
            DrawButton(TabRect(i), TabTitles[i], TextMain, (int)_page == i);
        }

        DrawRect(new Rect2(278, 120, 332, 192), Cell);
        DrawRect(new Rect2(278, 120, 332, 192), DimBorder, false, 1);
        if (_page == Page.Workshop)
        {
            DrawWorkshop();
        }
        else
        {
            DrawGrid();
            DrawItemDetail();
        }

        DrawQuickRow();
        DrawFeedback(snapshot);
    }

    private void DrawStatus(SimulationSnapshot snapshot)
    {
        var suit = Expedition.Survival;
        string location = Expedition.Outside ? "ВЫЛАЗКА" : snapshot.DockedStation ? "В ДОКЕ" : "НА БОРТУ";
        LabelAt(30, 37, 130, "ИНВЕНТАРЬ", Green, 17);
        LabelAt(164, 36, 215, $"{location}   /   ТЕМП. ТЕЛА {Decimal1(suit.BodyTemperatureC)} °C", TextDim);
        LabelAt(164, 50, 430, EnvironmentLine(suit), TextDim, 10);
        LabelAt(382, 36, 123, Integer(snapshot.Credits) + " кр", Yellow, 14, HorizontalAlignment.Right);
        DrawButton(CloseRect, Controls.Prompt(InputAction.UiBack) + " Назад", TextMain);

        Meter(30, "Здоровье", Integer(suit.Health), suit.Health / SurvivalState.MaxHealthValue, Green);
        Meter(178, suit.AirConverterActive ? "O2  Конвертор" : "O2  Запас", RunUiFormat.Time(suit.OxygenSeconds),
            suit.OxygenSeconds / suit.MaxOxygenSeconds, Cyan);
        Meter(326, "Энергия", Integer(suit.SuitEnergy), suit.SuitEnergy / suit.MaxSuitEnergy, Yellow);
        Meter(474, "Доза", Decimal1(suit.RadiationDose), suit.RadiationDose / 100,
            suit.RadiationDose > SurvivalSystem.RadiationDoseDamageThreshold ? Red : TextDim, warnLow: false);
    }

    /// <summary>
    /// Строка среды/защиты в шапке: локальная температура, токсины, доза и установленные модули.
    /// Значения берутся из снимка (профиль уже локальный — с учётом лавы/кислоты).
    /// </summary>
    private string EnvironmentLine(SurvivalSnapshot suit)
    {
        SuitHazardGear gear = SurfaceHazardModel.DetectGear(Expedition.Personal.Slots);
        string protection = SurfaceHudFormatter.GearSummary(gear);
        if (Expedition.Environment is not { } environment)
        {
            return protection;
        }

        int toxicity = (int)Math.Round(Math.Clamp(environment.ToxicityLevel, 0.0, 1.0) * 100.0);
        string dose = SurfaceHudFormatter.Dose(suit.RadiationDose * SurfaceHazardModel.DoseUnitMilliSv);
        string stage = SurfaceHazardModel.RadiationStageLabel(suit.RadiationDose * SurfaceHazardModel.DoseUnitMilliSv);
        if (!string.Equals(stage, "норма", StringComparison.Ordinal))
        {
            dose += " (" + stage + ")";
        }

        string cargo = SurvivalChemistry.CargoScanLine(Expedition.Personal.Slots, environment.RadiationLevel);
        return $"СРЕДА {SurfaceHudFormatter.Temperature(environment.TemperatureC)} · ТОКСИНЫ {toxicity}%"
            + $" · ДОЗА {dose} · {protection}"
            + (cargo.Length > 0 ? " · " + cargo : string.Empty);
    }

    private void Meter(int x, string title, string value, double ratio, Color tint, bool warnLow = true)
    {
        const int width = 136;
        var color = warnLow && ratio <= WarningLevel ? Red : tint;
        LabelAt(x, 61, width - 42, title, TextMain);
        LabelAt(x + width - 42, 61, 42, value, color, 12, HorizontalAlignment.Right);
        DrawRect(new Rect2(x, 67, width, 4), DimBorder);
        DrawRect(new Rect2(x, 67, (int)Math.Round(width * Math.Clamp(ratio, 0, 1)), 4), color);
    }

    private void DrawGrid()
    {
        var container = CurrentContainer;
        int used = container.Slots.Count(slot => slot is not null);
        bool full = used == Count || container.WeightKg >= container.MaxWeightKg;
        string cells = Count > SlotsPerPage ? $"{FirstVisible + 1}–{EndVisible} / {Count}" : $"Слоты  {used} / {Count}";
        LabelAt(30, 136, 100, cells, full ? Yellow : TextMain);
        LabelAt(130, 136, 135, $"{Decimal1(container.WeightKg)} / {Decimal1(container.MaxWeightKg)} кг",
            full ? Yellow : Cyan, 12, HorizontalAlignment.Right);
        for (int i = FirstVisible; i < EndVisible; i++)
        {
            Rect2 rect = SlotRect(i);
            bool selected = Selected == i;
            DrawCell(rect, selected);
            if (container.Slots[i] is not { } stack)
            {
                DrawRect(new Rect2(rect.GetCenter() - Vector2.One, new Vector2(2, 2)), DimBorder);
                continue;
            }

            var item = ItemDefs.GetById(stack.ItemId);
            bool large = Columns == BackpackColumns;
            DrawGlyph(item, rect.GetCenter() - new Vector2(0, large ? 6 : 5), large ? 1.5f : 1);
            if (large)
            {
                LabelAt(rect.Position.X + 2, rect.End.Y - 6, rect.Size.X - 4, ShortName(item), TextMain,
                    10, HorizontalAlignment.Center);
            }

            if (stack.Count > 1)
            {
                var badge = new Rect2(rect.End.X - 17, large ? rect.Position.Y + 1 : rect.End.Y - 15, 16, 14);
                DrawRect(badge, PanelBg);
                LabelAt(badge.Position.X, badge.End.Y - 3, badge.Size.X, stack.Count.ToString(), Yellow,
                    10, HorizontalAlignment.Center);
            }

            if (item.IsMultitool)
            {
                DrawRect(new Rect2(rect.Position.X + 2, rect.End.Y - 4,
                    (rect.Size.X - 4) * stack.DurabilityPercent / 100, 2), Green);
            }

            if (_page == Page.Backpack && i == Expedition.ActiveToolSlot)
            {
                DrawRect(new Rect2(rect.Position + new Vector2(4, 4), new Vector2(5, 5)), Green);
            }
        }
    }

    private void DrawItemDetail()
    {
        if (Stack is not { } stack)
        {
            LabelAt(DetailX, 149, DetailWidth, $"Свободная ячейка  {Selected + 1}", TextMain, 14);
            Paragraph(179, _page == Page.Hold
                ? $"Выберите предмет в рюкзаке и нажмите {TransferKey}, чтобы оставить его на корабле."
                : "Здесь поместится новая находка. Добыча на поверхности попадает в рюкзак автоматически.", TextDim);
        }
        else
        {
            var item = ItemDefs.GetById(stack.ItemId);
            string info = $"{stack.Count} шт.   /   {Decimal1(stack.TotalWeightKg)} кг";
            if (item.IsMultitool && _page == Page.Backpack)
            {
                info += Expedition.ActiveToolSlot == Selected ? "   /   Выбран" : "   /   Не выбран";
                info += $"   /   Прочность {stack.DurabilityPercent}%";
            }
            else if (item.Kind == InventoryItemKind.Resource)
            {
                info += $"   /   {Integer(item.BaseValue)} кр за шт.";
            }
            else if (item.Kind == InventoryItemKind.SuitModule)
            {
                info += _page == Page.Backpack ? "   /   Установлен" : "   /   На хранении";
            }

            LabelAt(DetailX, 143, DetailWidth, item.Name, TextMain, 14);
            LabelAt(DetailX, 164, DetailWidth, info, Cyan);
            Paragraph(184, item.Effect, TextMain);
            string scan = SurvivalChemistry.ItemScanLine(
                stack, Expedition.Environment?.RadiationLevel ?? 0.0);
            Paragraph(217, scan.Length > 0 ? scan + "\n" + item.Description : item.Description,
                scan.Length > 0 ? Yellow : TextDim);
            if (CanOperate && _quick < 0)
            {
                DrawItemActions(item, stack);
            }
        }
    }

    private void DrawItemActions(ItemDef item, ItemStack stack)
    {
        Color transfer = Expedition.Outside ? TextDim : Cyan;
        if (_page == Page.Hold)
        {
            DrawButton(PrimaryRect, $"{ConfirmKey} В рюкзак ×{Quantity}", transfer);
        }
        else
        {
            if (CanUse(item))
            {
                DrawButton(PrimaryRect, ConfirmKey + (item.IsMultitool ? " Выбрать" : " Применить"), Green);
            }

            DrawButton(SecondaryRect, $"{TransferKey} В трюм ×{Quantity}", transfer);
            if (item.Kind == InventoryItemKind.Resource)
            {
                string price = Integer(item.BaseValue * Quantity);
                DrawButton(SaleRect, $"{Controls.Prompt(InputAction.MarketSell)} Продать · {price} кр",
                    _snapshot!.DockedStation ? Yellow : TextDim);
            }
        }

        if (stack.Count > 1)
        {
            DrawButton(QuantityRect, $"{QuantityKey} Кол-во  {Quantity} / {stack.Count}", TextMain);
        }
    }

    private void DrawWorkshop()
    {
        for (int i = 0; i < RecipeCatalog.All.Count; i++)
        {
            var recipe = RecipeCatalog.All[i];
            var rect = SlotRect(i);
            DrawCell(rect, i == Selected);
            DrawGlyph(ItemDefs.GetById(recipe.OutputItemId), rect.Position + new Vector2(16, 13), 1);
            LabelAt(60, rect.Position.Y + 17, 200, recipe.Name, TextMain, 12);
        }

        var selected = RecipeCatalog.All[Selected];
        LabelAt(DetailX, 143, DetailWidth, $"{selected.Name} ×{selected.OutputCount}", TextMain, 14);
        Paragraph(163, ItemDefs.GetById(selected.OutputItemId).Effect, Cyan);
        LabelAt(DetailX, 202, DetailWidth, "МАТЕРИАЛЫ В РЮКЗАКЕ", TextDim, 10);
        int y = 220;
        bool ready = true;
        foreach (var ingredient in selected.Ingredients)
        {
            int have = 0;
            foreach (var slot in Expedition.Personal.Slots)
            {
                if (slot?.ItemId == ingredient.ItemId)
                {
                    have += slot.Count;
                }
            }

            bool enough = have >= ingredient.Count;
            ready &= enough;
            LabelAt(DetailX, y, DetailWidth - 60, ItemDefs.GetById(ingredient.ItemId).Name, TextMain);
            LabelAt(DetailX + DetailWidth - 60, y, 60, $"{have} / {ingredient.Count}",
                enough ? Green : Yellow, 12, HorizontalAlignment.Right);
            y += 19;
        }

        if (CanOperate && _quick < 0)
        {
            DrawButton(PrimaryRect, $"{ConfirmKey} Собрать", ready && !Expedition.Outside ? Green : TextDim);
        }
    }

    private void DrawQuickRow()
    {
        LabelAt(30, 334, 132, "БЫСТРЫЙ ДОСТУП", Cyan);
        string hint = ReadOnly ? "Снаряжением управляет пилот"
            : !CanOperate ? "Только просмотр до завершения посадки или взлёта"
            : _quick >= 0 ? "Выберите ячейку. Вверх или вниз — вернуться к предметам."
            : Pad ? $"{Controls.Prompt(InputAction.ShipInterior)} Выбрать быстрый слот"
            : "1–4 — назначить из рюкзака     Shift + 1–4 — применить";
        LabelAt(164, 334, 446, hint, CanOperate ? TextDim : Yellow, 11, HorizontalAlignment.Right);
        for (int i = 0; i < QuickCount; i++)
        {
            var rect = QuickRect(i);
            DrawCell(rect, i == _quick);
            LabelAt(rect.Position.X + 7, 367, 15, (i + 1).ToString(), Green, 13);
            int slot = Expedition.QuickSlots[i];
            if (slot >= 0 && Expedition.Personal.Slots[slot] is { } stack)
            {
                var item = ItemDefs.GetById(stack.ItemId);
                DrawGlyph(item, rect.Position + new Vector2(36, 20), 1);
                string name = ShortName(item) + (stack.Count > 1 ? $" ×{stack.Count}" : "");
                LabelAt(rect.Position.X + 52, 367, rect.Size.X - 56, name, TextMain);
            }
            else
            {
                LabelAt(rect.Position.X + 26, 367, rect.Size.X - 30, "Пусто", TextDim);
            }
        }

        if (CanOperate && _quick >= 0)
        {
            DrawButton(PrimaryRect, $"{ConfirmKey} Применить {_quick + 1}", Green);
            if (_page == Page.Backpack && Stack is not null)
            {
                DrawButton(SecondaryRect, $"{TransferKey} Назначить {_quick + 1}", Cyan);
            }
        }
    }

    private void DrawFeedback(SimulationSnapshot snapshot)
    {
        if (LatestNotice is { } notice && notice.Id != _openingNotice)
        {
            Paragraph(407, notice.Text, NoticeColor(notice.Kind), 30, 580);
        }
        else
        {
            string tip = snapshot.Landing.Phase is LandingPhase.Descent or LandingPhase.Takeoff
                ? "Во время посадки и взлёта инвентарь можно только просматривать."
                : Expedition.Outside ? "На поверхности время идёт. Вернитесь на борт для доступа к трюму и фабрикатору."
                : _page == Page.Workshop ? "Фабрикатор берёт материалы из рюкзака. Заберите нужные предметы из трюма."
                : "Станция покупает добычу из рюкзака. При эвакуации всё в трюме останется целым.";
            Paragraph(407, tip, Expedition.Outside ? Yellow : TextDim, 30, 580);
        }

        DrawRect(new Rect2(30, 436, 580, 1), DimBorder);
        string tabs = Controls.Glyph(InputAction.UiTabPrev) + " / " + Controls.Glyph(InputAction.UiTabNext);
        string move = Pad ? "Крестовина" : "Стрелки / WASD";
        LabelAt(30, 457, 580, $"{move} — выбор     {tabs} — вкладки     {Controls.Glyph(InputAction.UiBack)} — назад",
            TextMain, 11, HorizontalAlignment.Center);
    }

    private void DrawCell(Rect2 rect, bool selected)
    {
        bool hover = rect.HasPoint(_pointer);
        DrawRect(rect, selected ? Highlight : hover ? Hover : Cell);
        DrawRect(rect, selected ? Green : hover ? Cyan : DimBorder, false, selected ? 2 : 1);
    }

    private void DrawButton(Rect2 rect, string text, Color color, bool selected = false)
    {
        DrawCell(rect, selected);
        LabelAt(rect.Position.X + 3, rect.GetCenter().Y + 4, rect.Size.X - 6, text, selected ? Green : color,
            12, HorizontalAlignment.Center);
    }

    private void LabelAt(float x, float y, float width, string text, Color color, int size = 11,
        HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var font = ThemeDB.FallbackFont;
        DrawString(font, new Vector2(x, y), FitSingleLine(font, text, width, size), align, width, size, color);
    }

    private void Paragraph(int y, string text, Color color, int x = DetailX, int width = DetailWidth)
    {
        const int size = 11;
        const int lines = 2;
        var font = ThemeDB.FallbackFont;
        string fitted = FitMultiline(font, text, width, size, lines, out _);
        DrawMultilineString(font, new Vector2(x, y), fitted, HorizontalAlignment.Left, width, size, lines, color);
    }

    private static string ShortName(ItemDef item) => item.Id switch
    {
        ItemDefs.MultitoolMkIId => "Mk-I",
        ItemDefs.MultitoolMkIIId => "Mk-II",
        ItemDefs.MultitoolMkIIIId => "Mk-III",
        ItemDefs.AirConverterId => "Воздух",
        ItemDefs.OxygenTankSmallId => "Баллон",
        ItemDefs.OxygenCartridgeId => "Картридж",
        ItemDefs.IronOreId => "Железо",
        ItemDefs.RareEarthMetalsId => "Редкозем",
        ItemDefs.CrudeOilId => "Нефть",
        _ => item.Name.Split(' ', 2)[0],
    };

    // Глиф строится из прямоугольников на сетке 16×16. Силуэт показывает назначение, цвет руды — редкость.
    private void DrawGlyph(ItemDef item, Vector2 center, float scale)
    {
        Vector2 start = center - Vector2.One * (8 * scale);
        void Block(int x, int y, int w, int h, Color color)
        {
            var from = (start + new Vector2(x, y) * scale).Round();
            var to = (start + new Vector2(x + w, y + h) * scale).Round();
            DrawRect(new Rect2(from, to - from), color);
        }

        switch (item.Kind)
        {
            case InventoryItemKind.Multitool:
                Block(3, 5, 3, 10, TextDim);
                Block(1, 3, 11, 5, TextMain);
                Block(12, 4, 3, 3, Yellow);
                Block(3, 4, 5, 2, Cell);
                Block(3, 4, (int)item.Tier + 1, 2, Cyan);
                Block(6, 8, 2, 2, Yellow);
                break;
            case InventoryItemKind.Consumable when item.Consumable?.Kind == ConsumableEffectKind.Oxygen:
                Block(5, 0, 6, 2, TextMain);
                Block(7, 2, 2, 2, TextDim);
                Block(4, 4, 8, 11, Cyan);
                Block(5, 5, 2, 8, TextMain);
                Block(4, 10, 8, 2, Cell);
                break;
            case InventoryItemKind.Consumable when item.Consumable?.Kind == ConsumableEffectKind.Energy:
                Block(6, 0, 4, 2, TextMain);
                Block(3, 2, 10, 13, TextMain);
                Block(4, 3, 8, 11, Cell);
                for (int i = 0; i < 3; i++)
                {
                    Block(5, 5 + 3 * i, 6, 2, Yellow);
                }

                break;
            case InventoryItemKind.Consumable:
                Block(5, 1, 6, 3, TextDim);
                Block(1, 4, 14, 10, TextMain);
                Block(7, 5, 2, 8, Red);
                Block(4, 8, 8, 2, Red);
                break;
            case InventoryItemKind.SuitModule:
                Block(1, 3, 14, 10, TextDim);
                Block(3, 1, 10, 14, TextMain);
                Block(4, 3, 8, 10, Cell);
                for (int i = 0; i < 3; i++)
                {
                    Block(5, 4 + 3 * i, 6, 2, item.Id == ItemDefs.FilterId ? Green : Cyan);
                }

                break;
            case InventoryItemKind.GiftBox:
                Block(2, 5, 12, 10, Red);
                Block(1, 4, 14, 3, Yellow);
                Block(7, 2, 2, 13, Yellow);
                Block(4, 1, 3, 2, Yellow);
                Block(9, 1, 3, 2, Yellow);
                break;
            case InventoryItemKind.Resource when item.Id is ItemDefs.PlantsId or ItemDefs.FiberId or ItemDefs.PlantFoodId:
                Block(7, 6, 2, 9, TextMain);
                Block(8, 1, 7, 5, Green);
                Block(1, 5, 6, 5, Green);
                Block(5, 9, 3, 2, Green);
                break;
            case InventoryItemKind.Resource when item.Id is ItemDefs.WaterId or ItemDefs.CrudeOilId or ItemDefs.AcidReagentsId:
                Color liquid = item.Id == ItemDefs.WaterId ? Cyan : item.Id == ItemDefs.CrudeOilId ? Yellow : Green;
                for (int i = 0; i < 5; i++)
                {
                    Block(7 - i, 1 + i * 2, 2 + i * 2, 2, liquid);
                }

                Block(4, 11, 8, 2, liquid);
                Block(6, 13, 4, 1, liquid);
                Block(5, 8, 2, 3, TextMain);
                break;
            case InventoryItemKind.Resource when item.Id is ItemDefs.IceId or ItemDefs.CrystalsId or ItemDefs.QuartzId:
                Block(5, 2, 6, 12, item.Id == ItemDefs.IceId ? Cyan : Yellow);
                Block(8, 2, 3, 12, TextMain);
                Block(7, 0, 2, 16, TextMain);
                Block(3, 5, 2, 6, TextDim);
                Block(11, 5, 2, 6, TextDim);
                break;
            default:
                Color tint = item.Rarity switch
                {
                    ItemRarity.Rare => Yellow,
                    ItemRarity.Uncommon => Cyan,
                    ItemRarity.Epic => new Color(0.86f, 0.49f, 1),
                    _ => TextDim,
                };
                Block(1, 7, 14, 6, tint.Darkened(0.3f));
                Block(3, 4, 10, 7, tint);
                Block(6, 2, 5, 2, tint);
                Block(5, 5, 4, 2, TextMain);
                Block(3, 7, 2, 2, TextMain);
                break;
        }
    }
}
