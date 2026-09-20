using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace NameTagHangGuard;

public sealed class GuardSystem : ModSystem
{
    private ICoreClientAPI? api;
    private Harmony? harmony;
    private bool active;
    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Client;
    public override double ExecuteOrder() => 1;

    public override void StartClientSide(ICoreClientAPI api)
    {
        this.api = api;
        Guard.Logger = api.Logger;
        TryInstall();
        api.Event.LevelFinalize += TryInstall;
        api.ChatCommands.Create("nametagguard").WithDescription("Name-tag hang guard status")
            .HandleWith(_ => TextCommandResult.Success($"Name Tag Hang Guard: {(active ? "active" : "inactive (see client-main.log)")}; blocked {Guard.Blocked}; safety cap {Guard.MaxDistance} blocks."));
    }

    private void TryInstall()
    {
        if (active || api == null) return;
        var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a =>
            a.GetType("thebasics.ModSystems.ChatUiSystem.NameTagRenderRangePatches") != null);
        if (assembly == null)
        {
            api.Logger.Notification("[Name Tag Hang Guard] The Basics not loaded; guard inactive. Will retry when the world finishes loading.");
            return;
        }
        try
        {
            var targets = Guard.Resolve(assembly);
            if (targets.NameTag == null || targets.Ray == null)
            {
                api.Logger.Error("[Name Tag Hang Guard] Unsupported The Basics method signatures; guard NOT active.");
                return;
            }
            harmony = new Harmony(Guard.HarmonyId);
            Guard.Install(harmony, targets.NameTag, targets.Ray);
            active = true;
            api.Logger.Notification("[Name Tag Hang Guard] Active: bounded The Basics name-tag LOS to 128 blocks. Other visibility/hearing calls unchanged.");
        }
        catch (Exception ex)
        {
            api.Logger.Error("[Name Tag Hang Guard] Could not install; guard NOT active: {0}", ex);
        }
    }

    public override void Dispose()
    {
        if (api != null) api.Event.LevelFinalize -= TryInstall;
        harmony?.UnpatchAll(Guard.HarmonyId);
        active = false;
        Guard.Logger = null;
        api = null;
        base.Dispose();
    }
}
