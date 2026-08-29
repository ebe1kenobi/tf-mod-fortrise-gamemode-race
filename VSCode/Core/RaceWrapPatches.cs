using System.Collections.Generic;
using FortRise;
using HarmonyLib;
using Microsoft.Xna.Framework;
using TowerFall;

namespace TFModFortRiseRace
{
  /// <summary>
  /// Coupe ENTIEREMENT le bouclage d'ecran pendant une course.
  ///
  /// **La piste est close : personne n'a besoin de boucler.** Elle est bordee de pierre
  /// sur ses quatre cotes et chaque couloir est un tube ferme. Le bouclage n'a donc
  /// rien a rattraper.
  ///
  /// **Mais laisse actif, il ferait des degats partout.** Il est cable en dur sur 320
  /// par 240 pixels et en coordonnees ABSOLUES : teleportations, hitbox fantomes a
  /// trois cent vingt pixels, tests de collision modulo, rendus et lumieres dupliques.
  /// Sur une piste de trois mille pixels, tout cela se declenche a tort des le
  /// deuxieme ecran - un archer qui court se verrait en double et se cognerait a des
  /// murs qui ne sont pas la.
  /// </summary>
  public class RaceWrapPatches : IHookable
  {
    public static void Load(IHarmony harmony)
    {
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(LevelEntity), "EnforceScreenWrap"),
          prefix: new HarmonyMethod(EnforceScreenWrap_patch));

      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(WrapHitbox), "BuildHitList"),
          prefix: new HarmonyMethod(BuildHitList_patch));

      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(WrapMath), nameof(WrapMath.ApplyWrapX)),
          prefix: new HarmonyMethod(ApplyWrapX_patch));

      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(WrapMath), nameof(WrapMath.ApplyWrapY)),
          prefix: new HarmonyMethod(ApplyWrapY_patch));

      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(LevelEntity), nameof(LevelEntity.Render)),
          prefix: new HarmonyMethod(Render_patch));

      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(LevelEntity), nameof(LevelEntity.DrawLight)),
          prefix: new HarmonyMethod(DrawLight_patch));
    }

    /// <summary>Combien de fois le bouclage a ete LAISSE PASSER. Zero attendu.</summary>
    private static int leaked;

    /// <summary>Remet le compteur a zero au debut d'une manche.</summary>
    public static void Reset()
    {
      leaked = 0;
    }

    /// <summary>
    /// Aucune teleportation d'un bord a l'autre.
    ///
    /// Le compteur est la parce qu'un archer pose a 709 se retrouvait a -8 : le
    /// bouclage du jeu ramene tout dans 320x240, et c'est exactement le genre de saut
    /// qu'il produit. Si ce garde laisse passer, on veut le SAVOIR plutot que de le
    /// deduire.
    /// </summary>
    private static bool EnforceScreenWrap_patch(LevelEntity __instance)
    {
      if (RaceRenderPatches.IsRaceActive())
      {
        return false;
      }

      if (leaked < 3)
      {
        leaked++;
        Logger.Info($"[Race] bouclage LAISSE PASSER sur {__instance.GetType().Name}"
            + $" a {__instance.X:0},{__instance.Y:0} - course active ? non");
      }

      return true;
    }

    /// <summary>Une seule hitbox reelle, pas de fantomes.</summary>
    private static bool BuildHitList_patch(WrapHitbox __instance, List<Rectangle> hitList)
    {
      if (!RaceRenderPatches.IsRaceActive())
      {
        return true;
      }

      hitList.Clear();
      hitList.Add(__instance.Bounds);
      return false;
    }

    private static bool ApplyWrapX_patch(float x, ref float __result)
    {
      if (!RaceRenderPatches.IsRaceActive())
      {
        return true;
      }

      __result = x;
      return false;
    }

    private static bool ApplyWrapY_patch(float y, ref float __result)
    {
      if (!RaceRenderPatches.IsRaceActive())
      {
        return true;
      }

      __result = y;
      return false;
    }

    /// <summary>Une seule copie a l'ecran, pas de rendus decales.</summary>
    private static bool Render_patch(LevelEntity __instance)
    {
      if (!RaceRenderPatches.IsRaceActive())
      {
        return true;
      }

      __instance.DoWrapRender();
      return false;
    }

    /// <summary>Une seule lumiere, pas de halos fantomes.</summary>
    private static bool DrawLight_patch(LevelEntity __instance, LightingLayer layer)
    {
      if (!RaceRenderPatches.IsRaceActive())
      {
        return true;
      }

      layer.DrawLight(__instance.Position, __instance.LightRadius, layer.Sine,
          __instance.LightColor * __instance.LightAlpha);
      return false;
    }
  }
}
