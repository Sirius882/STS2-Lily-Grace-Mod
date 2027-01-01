using System;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;

namespace Lily.Patches;

/// <summary>
/// 莉莉定制版「美味饼干」（YummyCookie）遗物图标补丁：
/// 当持有者为莉莉（或图鉴随机抽中莉莉）时，切换为单片百合花瓣造型的定制饼干图标。
/// </summary>
internal static class LilyYummyCookiePatch
{
    private const string SmallIconPath = "res://lily/images/relics/yummy_cookie_lily.png";
    private const string OutlineIconPath = "res://lily/images/relics/yummy_cookie_lily_outline.png";
    private const string BigIconPath = "res://lily/images/relics/big/yummy_cookie_lily.png";

    private static readonly FieldInfo? CachedRandomCharacterField =
        AccessTools.Field(typeof(YummyCookie), "_cachedRandomCharacter");

    private static bool IsOwnedByLily(RelicModel? model)
    {
        return model is YummyCookie cookie &&
               !cookie.IsCanonical &&
               cookie.Owner?.Character is Lily.Core.Lily;
    }

    private static bool IsLilyYummyCookie(RelicModel? model)
    {
        if (model is not YummyCookie cookie)
        {
            return false;
        }

        if (cookie.IsCanonical || cookie.Owner == null)
        {
            return CachedRandomCharacterField?.GetValue(null) is Lily.Core.Lily;
        }

        return cookie.Owner.Character is Lily.Core.Lily;
    }

    private static bool TryLoadTexture(string path, out Texture2D texture)
    {
        texture = null!;
        try
        {
            Texture2D? loaded = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
            if (loaded != null)
            {
                texture = loaded;
                return true;
            }
        }
        catch
        {
        }
        return false;
    }

    [HarmonyPatch(typeof(RelicModel), nameof(RelicModel.PackedIconPath), MethodType.Getter)]
    internal static class PackedIconPathPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(RelicModel __instance, ref string __result)
        {
            if (IsOwnedByLily(__instance))
            {
                __result = SmallIconPath;
                return false;
            }
            return true;
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(RelicModel __instance, ref string __result)
        {
            if (IsLilyYummyCookie(__instance))
            {
                __result = SmallIconPath;
            }
        }
    }

    [HarmonyPatch(typeof(RelicModel), "PackedIconOutlinePath", MethodType.Getter)]
    internal static class PackedIconOutlinePathPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(RelicModel __instance, ref string __result)
        {
            if (IsOwnedByLily(__instance))
            {
                __result = OutlineIconPath;
                return false;
            }
            return true;
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(RelicModel __instance, ref string __result)
        {
            if (IsLilyYummyCookie(__instance))
            {
                __result = OutlineIconPath;
            }
        }
    }

    [HarmonyPatch(typeof(RelicModel), "BigIconPath", MethodType.Getter)]
    internal static class BigIconPathPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(RelicModel __instance, ref string __result)
        {
            if (IsOwnedByLily(__instance))
            {
                __result = BigIconPath;
                return false;
            }
            return true;
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(RelicModel __instance, ref string __result)
        {
            if (IsLilyYummyCookie(__instance))
            {
                __result = BigIconPath;
            }
        }
    }

    [HarmonyPatch(typeof(RelicModel), nameof(RelicModel.Icon), MethodType.Getter)]
    internal static class IconGetterPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(RelicModel __instance, ref Texture2D __result)
        {
            if (IsOwnedByLily(__instance) && TryLoadTexture(SmallIconPath, out Texture2D tex))
            {
                __result = tex;
                return false;
            }
            return true;
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(RelicModel __instance, ref Texture2D __result)
        {
            if (IsLilyYummyCookie(__instance) && TryLoadTexture(SmallIconPath, out Texture2D tex))
            {
                __result = tex;
            }
        }
    }

    [HarmonyPatch(typeof(RelicModel), nameof(RelicModel.IconOutline), MethodType.Getter)]
    internal static class IconOutlineGetterPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(RelicModel __instance, ref Texture2D __result)
        {
            if (IsOwnedByLily(__instance) && TryLoadTexture(OutlineIconPath, out Texture2D tex))
            {
                __result = tex;
                return false;
            }
            return true;
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(RelicModel __instance, ref Texture2D __result)
        {
            if (IsLilyYummyCookie(__instance) && TryLoadTexture(OutlineIconPath, out Texture2D tex))
            {
                __result = tex;
            }
        }
    }

    [HarmonyPatch(typeof(RelicModel), nameof(RelicModel.BigIcon), MethodType.Getter)]
    internal static class BigIconGetterPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(RelicModel __instance, ref Texture2D __result)
        {
            if (IsOwnedByLily(__instance) && TryLoadTexture(BigIconPath, out Texture2D tex))
            {
                __result = tex;
                return false;
            }
            return true;
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(RelicModel __instance, ref Texture2D __result)
        {
            if (IsLilyYummyCookie(__instance) && TryLoadTexture(BigIconPath, out Texture2D tex))
            {
                __result = tex;
            }
        }
    }
}
