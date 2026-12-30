using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Api.Data;
using BTD_Mod_Helper.Api.ModOptions;
using MelonLoader;

namespace UsefulUtilities;

public abstract class UsefulUtility : NamedModContent, IModSettings
{
    protected virtual bool CreateCategory => false;

    protected virtual string Icon => TextureExists(Name) ? GetTextureGUID(Name) : null!;

    protected virtual string DisableIfModPresent => Name;

    protected static MelonLogger.Instance MelonLogger => GetInstance<UsefulUtilitiesMod>().LoggerInstance;

    public override IEnumerable<ModContent> Load()
    {
        if (ModHelper.HasMod(DisableIfModPresent)) yield break;

        foreach (var nestedType in GetType().GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
        {
            mod.ApplyHarmonyPatches(nestedType);
        }

        OnLoad();
        yield return this;
    }

    public override void Register()
    {
        UsefulUtilitiesMod.UsefulUtilities[Name] = this;

        if (CreateCategory)
        {
            var category = new ModSettingCategory(DisplayName)
            {
                icon = Icon,
                collapsed = true
            };
            foreach (var setting in mod.ModSettings.Values.Where(setting => setting.source == this))
            {
                setting.category = category;
            }
        }

        OnRegister();
    }

    public virtual void OnLoad()
    {
    }

    public virtual void OnRegister()
    {
    }

    public virtual void OnSaveSettings()
    {
    }

    private int updateFailures;

    /// <summary>
    /// Keeps an error in one utility from stopping the others, and from filling the log every frame
    /// </summary>
    internal void TryUpdate(bool late = false)
    {
        if (updateFailures >= 3) return;

        try
        {
            if (late) OnLateUpdate();
            else OnUpdate();
        }
        catch (Exception e)
        {
            updateFailures++;
            ModHelper.Warning<UsefulUtilitiesMod>($"{Name} failed to update ({updateFailures}/3): {e}");
        }
    }

    public virtual void OnUpdate()
    {
    }

    public virtual void OnLateUpdate()
    {
    }

    public virtual void OnTitleScreen()
    {
    }

    public virtual void OnMainMenu()
    {
    }
}