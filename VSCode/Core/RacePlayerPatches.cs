using System;
using System.Reflection;
using FortRise;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Monocle;
using MonoMod.Utils;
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

      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(Player), nameof(Player.HUDRender)),
          prefix: new HarmonyMethod(typeof(RacePlayerPatches), nameof(HUDRender_patch)));

      // Le compteur de fleches n'a rien a compter ici : le carquois reste vide et l'arc
      // sert au grappin. C'est ArrowHUD.Render qu'on saute, et non Player.HUDRender qui
      // l'appelle : cette derniere tient en trois lignes, donc de celles que le JIT
      // recopie dans son appelant - un patch pose dessus ne partirait pas toujours. Et
      // la prendre en entier emporterait l'indicateur de joueur, qui lui doit rester.
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(ArrowHUD), nameof(ArrowHUD.Render)),
          prefix: new HarmonyMethod(typeof(RacePlayerPatches), nameof(ArrowHUD_patch)));

      // **Le replacement d'urgence du jeu est coupe ici.**
      //
      // A la fin de Player.Added, SpawnedInsideSolidCheck cherche le premier solide
      // touche et fait Bottom = entity.Top. L'idee tient dans une salle ordinaire, ou ce
      // solide est un bloc : l'archer remonte de quelques pixels. Sur un circuit
      // engendre, le solide est LevelTiles - une SEULE entite qui couvre le niveau
      // entier - et son sommet est l'ordonnee zero : l'archer part en haut du monde,
      // hors de l'ecran, pour ne plus bouger.
      //
      // Ce secours ne peut donc rien secourir ici, et il ne peut que nuire. La zone de
      // depart est degagee de son cote (voir RaceTrack.ClearStart), et la manche cherche
      // une place libre avant de poser - c'est a eux de garantir qu'un archer ne nait
      // pas dans la pierre, pas a une regle ecrite pour une salle de 320 sur 240.
      MethodInfo spawnCheck = AccessTools.DeclaredMethod(typeof(Player),
          "SpawnedInsideSolidCheck");

      if (spawnCheck != null)
      {
        harmony.Patch(spawnCheck,
            prefix: new HarmonyMethod(typeof(RacePlayerPatches), nameof(SpawnedInside_patch)));
      }
      else
      {
        Logger.Error("[Race] Player.SpawnedInsideSolidCheck introuvable : un archer pose "
            + "dans la pierre sera renvoye en haut du circuit");
      }

      // La visee libre, sans toucher aux variantes du joueur : le jeu decide de
      // l'arrondi a huit directions en passant "snap" a GetAimDirection, et l'on repond
      // a sa place. Un grappin lance a quinze degres pres rate son point d'ancrage,
      // alors qu'une fleche a quinze degres pres touche encore - la precision compte
      // donc plus ici que dans le jeu d'origine.
      MethodInfo aim = AccessTools.DeclaredMethod(typeof(PlayerInput),
          nameof(PlayerInput.GetAimDirection));

      if (aim != null)
      {
        harmony.Patch(aim,
            prefix: new HarmonyMethod(typeof(RacePlayerPatches), nameof(GetAimDirection_patch)));
      }
    }

    /// <summary>Le grappin part a l'angle exact du stick.</summary>
    public static void GetAimDirection_patch(ref bool snap)
    {
      if (RaceRenderPatches.IsRaceActive())
      {
        snap = false;
      }
    }

    /// <summary>Qui tenait le bouton de tir a l'image precedente.</summary>
    private static readonly bool[] aiming = new bool[8];

    /// <summary>Combien de fois le secours aurait agi. Zero attendu, une fois la zone degagee.</summary>
    private static int rescued;

    /// <summary>Remet le compte a zero au debut d'une manche.</summary>
    public static void Reset()
    {
      rescued = 0;

      // Monocle n'appelle ni Removed ni ne vide Scene en fin de manche : un archer qui
      // finissait la precedente le bouton enfonce serait cru en train de le tenir
      // encore, et son premier appui ne compterait pas comme un debut.
      Array.Clear(aiming, 0, aiming.Length);
    }

    /// <summary>
    /// Coupe le replacement d'urgence, et DIT s'il aurait agi.
    ///
    /// On ne se contente pas de le couper : s'il aurait agi, c'est qu'un archer nait
    /// encore dans la pierre, et cela reste un defaut a corriger a la source. Le silence
    /// serait pire que le symptome - c'est lui qui a coute trois essais.
    /// </summary>
    public static bool SpawnedInside_patch(Player __instance)
    {
      if (!RaceRenderPatches.IsRaceActive())
      {
        return true;
      }

      try
      {
        // On ne parle que s'il AURAIT agi : le secours est appele pour chaque archer,
        // et le dire a chaque fois noierait le seul cas qui compte - celui ou un archer
        // nait dans la pierre, ce qui reste un defaut a corriger a la source.
        Entity hit = rescued < 4 ? __instance.CollideFirst(GameTags.Solid) : null;

        if (hit != null)
        {
          rescued++;

          Logger.Info($"[Race] P{__instance.PlayerIndex + 1} naissait dans la pierre a"
              + $" {__instance.X:0},{__instance.Y:0} - touche {hit.GetType().Name}"
              + $" dont le sommet est {hit.Top:0}. Secours ignore.");
        }
      }
      catch (Exception)
      {
      }

      return false;
    }

    /// <summary>Aucun compteur de fleches pendant une course.</summary>
    public static bool ArrowHUD_patch()
    {
      return !RaceRenderPatches.IsRaceActive();
    }

    /// <summary>
    /// Range l'arc et le viseur.
    ///
    /// <b>Ils ne se cachent pas de la meme facon, et c'est ce qui compte ici.</b>
    /// <c>bowSprite.Visible</c> est pose pendant l'update, donc apres lui on a le
    /// dernier mot ; <c>aimer.Visible</c>, lui, est reecrit dans
    /// <c>Player.DoWrapRender</c> - au moment du DESSIN, apres tout correctif pose sur
    /// l'update, et juste avant le trait qui le trace. On reduit donc le viseur a une
    /// taille nulle, ce que rien ne remet en place : le jeu ecrit sa rotation, sa
    /// visibilite et sa couleur, jamais son echelle.
    ///
    /// Le viseur est une pointe de FLECHE : elle annonce ici un tir qui n'arrivera
    /// jamais, puisque le bouton lance un grappin.
    /// </summary>
    private static void HideBow(Player player)
    {
      using var data = DynamicData.For(player);

      var bow = data.Get<Sprite<string>>("bowSprite");

      if (bow != null)
      {
        bow.Visible = false;
      }

      var aimer = data.Get<Image>("aimer");

      if (aimer != null)
      {
        aimer.Visible = false;
        aimer.Scale = Vector2.Zero;
      }
    }

    /// <summary>
    /// Supprime les copies FANTOMES du compteur de fleches.
    ///
    /// <b>C'est ce qu'on prenait pour des archers invisibles.</b>
    /// <c>GameplayLayer.BatchedRender</c> dessine le compteur de chaque archer CINQ
    /// fois : une fois a sa place, puis quatre fois decale de 320 et de 240 pixels, en
    /// dur, pour couvrir le bouclage de l'ecran. Sur un circuit de mille pixels ce
    /// bouclage n'existe pas - on l'a coupe - mais les copies, elles, continuaient
    /// d'etre dessinees a trois cents pixels de leur archer, en plein mur. On voyait donc
    /// des compteurs sans personne dessous, et un archer bien reel ailleurs.
    ///
    /// Le parametre <c>wrapped</c> distingue exactement la vraie du fantome : le jeu le
    /// pose lui-meme a vrai pour les quatre copies.
    /// </summary>
    public static bool HUDRender_patch(bool wrapped)
    {
      return !(wrapped && RaceRenderPatches.IsRaceActive());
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
        // Sortir de la visee est la premiere ligne du ShootArrow d'origine, et elle est
        // obligatoire : sans elle l'archer reste en Aiming et Player.Update rappelle
        // ShootArrow a CHAQUE image tant que le bouton est relache.
        __instance.Aiming = false;

        // Le relachement LACHE tout. C'est le second bout du meme appui : on lance en
        // appuyant, on se decroche en relachant, et il n'y a rien a retrouver au bon
        // moment.
        RaceGrapple.Let(__instance.PlayerIndex);
        aiming[__instance.PlayerIndex] = false;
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
        HideBow(__instance);

        int index = __instance.PlayerIndex;

        if (index >= 0 && index < aiming.Length)
        {
          // **Le DEBUT de l'appui lance le fer**, et non sa fin. Le jeu pose Aiming tant
          // que le bouton de tir est tenu : on guette donc le front montant, ce que la
          // seule valeur du moment ne donne pas.
          if (__instance.Aiming && !aiming[index])
          {
            RaceGrapple.Fire(__instance);
          }

          if (__instance.Aiming)
          {
            RaceGrapple.Hold(__instance);
          }

          aiming[index] = __instance.Aiming;
        }

        RaceGrapple.Constrain(__instance);
      }
      catch (Exception e)
      {
        Logger.Error("RacePlayerPatches.Update: " + e);
      }
    }
  }
}
