using System;

namespace DarkSpace.Core.Clans;

/// <summary>Правила ролей и прав клана.</summary>
public static class ClanRoleRules
{
    /// <summary>Все допустимые роли в порядке старшинства.</summary>
    public static readonly ClanRole[] AllRoles =
    {
        ClanRole.Leader,
        ClanRole.Officer,
        ClanRole.Master,
        ClanRole.Fighter,
        ClanRole.Novice,
    };

    /// <summary>Проверяет, что значение является допустимой ролью.</summary>
    /// <param name="role">Проверяемая роль.</param>
    public static bool IsValidRole(ClanRole role) => (int)role >= (int)ClanRole.Leader && (int)role <= (int)ClanRole.Novice;

    /// <summary>Возвращает русское название роли.</summary>
    /// <param name="role">Роль клана.</param>
    public static string GetTitle(ClanRole role) => role switch
    {
        ClanRole.Leader => "Лидер",
        ClanRole.Officer => "Офицер",
        ClanRole.Master => "Мастер",
        ClanRole.Fighter => "Боец",
        ClanRole.Novice => "Послушник",
        _ => "Послушник",
    };

    /// <summary>Возвращает числовой ранг роли (меньше — старше).</summary>
    /// <param name="role">Роль клана.</param>
    public static int GetRank(ClanRole role) => (int)role;

    /// <summary>Проверяет, что роль не младше требуемой.</summary>
    /// <param name="role">Проверяемая роль.</param>
    /// <param name="required">Требуемая роль.</param>
    public static bool IsAtLeast(ClanRole role, ClanRole required) => (int)role <= (int)required;

    /// <summary>Возвращает набор прав для роли.</summary>
    /// <param name="role">Роль клана.</param>
    public static ClanPermission GetPermissions(ClanRole role)
    {
        if (!IsValidRole(role))
        {
            return ClanPermission.None;
        }

        return role switch
        {
            ClanRole.Leader => ClanPermission.Invite
                | ClanPermission.ManageApplications
                | ClanPermission.KickLower
                | ClanPermission.EditProfile
                | ClanPermission.ManageJoinPolicy
                | ClanPermission.WithdrawTreasury
                | ClanPermission.ManageStorage
                | ClanPermission.ManageGoals
                | ClanPermission.ManageUpgrades
                | ClanPermission.ManageBases
                | ClanPermission.SetRoles
                | ClanPermission.TransferLeadership
                | ClanPermission.Disband
                | ClanPermission.ManageDiplomacy
                | ClanPermission.ManageMeetings
                | ClanPermission.Deposit
                | ClanPermission.Contribute
                | ClanPermission.Chat,
            ClanRole.Officer => ClanPermission.Invite
                | ClanPermission.ManageApplications
                | ClanPermission.KickLower
                | ClanPermission.EditProfile
                | ClanPermission.WithdrawTreasury
                | ClanPermission.ManageStorage
                | ClanPermission.ManageGoals
                | ClanPermission.ManageUpgrades
                | ClanPermission.ManageBases
                | ClanPermission.ManageMeetings
                | ClanPermission.Deposit
                | ClanPermission.Contribute
                | ClanPermission.Chat,
            ClanRole.Master => ClanPermission.ManageStorage
                | ClanPermission.ManageGoals
                | ClanPermission.ManageBases
                | ClanPermission.Deposit
                | ClanPermission.Contribute
                | ClanPermission.Chat,
            ClanRole.Fighter => ClanPermission.Deposit
                | ClanPermission.Contribute
                | ClanPermission.Chat,
            ClanRole.Novice => ClanPermission.Deposit
                | ClanPermission.Contribute
                | ClanPermission.Chat,
            _ => ClanPermission.None,
        };
    }

    /// <summary>Проверяет, есть ли у роли указанное право.</summary>
    /// <param name="role">Роль клана.</param>
    /// <param name="permission">Проверяемое право (одно или маска).</param>
    public static bool HasPermission(ClanRole role, ClanPermission permission)
        => permission != ClanPermission.None && (GetPermissions(role) & permission) == permission;
}
