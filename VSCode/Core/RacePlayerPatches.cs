using System;
using FortRise;
using HarmonyLib;
using TowerFall;

namespace TFModFortRiseRace
{
  /// <summary>
  /// Ce que devient un archer pendant une course : il ne tue pas, il ne meurt pas de
  /// l'autre, et son arc lance un grappin.
  ///
  /// <b>Personne ne peut tuer personne, et c'est la regle du mode.</b> Les couloirs
  /// etanches le garantissaient par la geometrie ; sur un circuit partage, il faut le
  /// dire. Deux interdictions suffisent : la fleche - on n'en tire plus, l'arc sert
  /// desormais au grappin - et le pietinement, qui est le seul autre moyen de tuer sans
  /// arme. Une course ou l'on peut se faire eliminer par celui qu'on double n'est plus
  /// une course, c'est un versus avec une ligne d'arrivee.
  /// </summary>
  public class RacePlayerPatches : IHookable
  {
    public static void Load(IHarmony harmony)
    {
      // ShootArrow est privee : nom en dur, pas de nameof possible. Prefix, parce
      // qu'il faut POUVOIR sauter la creation de la fleche.
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(Player), "ShootArrow"),
          prefix: new HarmonyMethod(typeof(RacePlayerPatches), nameof(ShootArrow_patch)));

      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(Player), nameof(Player.HurtBouncedOn)),
          prefix: new HarmonyMethod(typeof(RacePlayerPatches), nameof(HurtBouncedOn_patch)));

      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(Player), nameof(Player.Update)),
          postfix: new HarmonyMethod(typeof(RacePlayerPatches), nameof(Update_patch)));
    }

    /// <summary>
    /// Le relachement du bouton de tir lance ou lache le grappin.
    ///
    /// On rend false pour sauter le tir d'origine : il n'y a pas de fleche dans ce
    /// mode, et laisser passer l'appel ferait jouer l'echec du carquois vide a chaque
    /// lancer.
    ///
    /// Sortir de la visee est la premiere ligne du ShootArrow d'origine, et elle est
    /// obligatoire : sans elle l'archer reste en Aiming et Player.Update rappelle
    /// ShootArrow a CHAQUE image tant que le bouton est relache - le grappin partirait
    /// et se lacherait soixante fois par seconde.
    /// </summary>
    public static bool ShootArrow_patch(Player __instance)
    {
      if (!RaceRenderPatches.IsRaceActive())
      {
        return true;
      }

      try
      {
        __instance.Aiming = false;

        RaceGrapple.Toggle(__instance);
      }
      catch (Exception e)
      {
        Logger.Error("RacePlayerPatches.ShootArrow: " + e);
      }

      return false;
    }

    /// <summary>Sauter sur une tete ne fait plus rien.</summary>
    public static bool HurtBouncedOn_patch()
    {
      return !RaceRenderPatches.IsRaceActive();
    }

    /// <summary>
    /// La corde tire l'archer, apres qu'il a bouge.
    ///
    /// En POSTFIXE et pas ailleurs : la contrainte corrige une position, elle doit donc
    /// s'appliquer une fois la position posee. L'ordre entre deux entites d'une meme
    /// scene ne nous appartient pas, ce qui exclut de le faire depuis le grappin
    /// lui-meme.
    /// </summary>
    public static void Update_patch(Player __instance)
    {
      if (!RaceRenderPatches.IsRaceActive() || __instance.Dead)
      {
        return;
      }

      try
      {
        RaceGrapple.Constrain(__instance);
      }
      catch (Exception e)
      {
        Logger.Error("RacePlayerPatches.Update: " + e);
      }
    }
  }
}
