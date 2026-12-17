using System;
using System.Collections.Generic;

namespace DarkSpace.Core.PhysicsTheory;

/// <summary>Узел древа исследований «Струнная физика».</summary>
/// <remarks>
/// Узел ссылается на теорию кодекса, требует минимального уровня понимания, пререквизиты-узлы
/// и стоимость. Эффекты и риск — только данные: Phase 0 не подключает их к щитам, двигателям,
/// червоточинам или снимку мира.
/// </remarks>
/// <param name="Id">Стабильный идентификатор узла.</param>
/// <param name="Name">Русское название исследования.</param>
/// <param name="Branch">Ветка древа.</param>
/// <param name="TheoryId">Связанная теория кодекса.</param>
/// <param name="RequiredUnderstanding">Минимальный уровень понимания теории.</param>
/// <param name="Prerequisites">Идентификаторы узлов-пререквизитов.</param>
/// <param name="Cost">Стоимость исследования.</param>
/// <param name="Effects">Флаги эффектов, которые открывает узел.</param>
/// <param name="Magnitude">Условная величина эффекта (доля щита, множитель скорости и т. п.).</param>
/// <param name="Risk">Уровень риска исследования.</param>
/// <param name="AccidentChance">Вероятность аварии в диапазоне [0; 1].</param>
/// <param name="SideEffects">Побочные эффекты и обязательства.</param>
/// <param name="Accident">Описание возможной аварии.</param>
/// <param name="Unlocks">Что именно открывается по смыслу.</param>
public sealed record TheoryTechNode(
    string Id,
    string Name,
    TheoryBranch Branch,
    string TheoryId,
    int RequiredUnderstanding,
    IReadOnlyList<string> Prerequisites,
    TheoryCost Cost,
    TheoryEffectFlags Effects,
    double Magnitude,
    TheoryRiskLevel Risk,
    double AccidentChance,
    IReadOnlyList<string> SideEffects,
    string Accident,
    IReadOnlyList<string> Unlocks)
{
    /// <summary>Узел открывает хотя бы один флаг эффекта.</summary>
    public bool HasEffects => Effects != TheoryEffectFlags.None;

    /// <summary>Есть ли у узла пререквизиты.</summary>
    public bool HasPrerequisites => Prerequisites.Count > 0;

    /// <summary>Проверяет, открывает ли узел указанный эффект.</summary>
    /// <param name="flag">Проверяемый флаг.</param>
    /// <returns><see langword="true"/>, если флаг входит в эффекты узла.</returns>
    public bool HasEffect(TheoryEffectFlags flag)
        => flag != TheoryEffectFlags.None && (Effects & flag) == flag;
}