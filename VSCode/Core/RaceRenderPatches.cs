using System;
using FortRise;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Monocle;
using MonoMod.Utils;
using TowerFall;

namespace TFModFortRiseRace
{
  /// <summary>
  /// Ce qu'il faut deverrouiller pour qu'un niveau plus grand que 32x24 se charge et
  /// se dessine.
  ///
  /// **Le jeu ne connait qu'une taille de salle, et il la connait en dur.** Le
  /// chargeur lit trente-deux colonnes sur vingt-quatre rangees, et la planche de
  /// tuiles fait 320x240 pixels ; rien de tout cela ne se deduit du fichier. Une piste
  /// de trois cents colonnes se chargerait donc amputee - collisions justes sur le
  /// premier ecran, vide ensuite - sans la moindre erreur pour le dire.
  ///
  /// **Tout est borne au mode.** Chaque patche commence par demander si une manche de
  /// course est en cours et, sinon, laisse passer l'original tel quel. C'est ce qui
  /// permet a ce mod de cohabiter avec les autres : hors de sa manche, il n'existe pas.
  /// </summary>
  public class RaceRenderPatches : IHookable
  {
    public static void Load(IHarmony harmony)
    {
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(Calc), nameof(Calc.GetBitData)),
          prefix: new HarmonyMethod(GetBitData_patch));

      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(Calc), nameof(Calc.ReadCSVIntGrid)),
          prefix: new HarmonyMethod(ReadCSVIntGrid_patch));

      harmony.Patch(
          AccessTools.DeclaredConstructor(typeof(Tilemap), [typeof(int), typeof(int)]),
          prefix: new HarmonyMethod(Tilemap_ctor_patch));

      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(LevelTiles), nameof(LevelTiles.Added)),
          postfix: new HarmonyMethod(TilesAdded_patch));

      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(LevelBGTiles), nameof(LevelBGTiles.Added)),
          postfix: new HarmonyMethod(TilesAdded_patch));

      // Le rechargement a chaud de FortRise relit le .oel et rebatit les tuiles en
      // 32x24 EN DUR. Sur une piste engendree cela ne peut etre que faux : aucun
      // fichier ne la decrit. Methode privee, d'ou le nom en dur ; absente d'une
      // version future, on ne patche rien et le mod tourne comme avant.
      var onFileChanged = AccessTools.DeclaredMethod(typeof(Level), "OnFileChanged");

      if (onFileChanged != null)
      {
        harmony.Patch(onFileChanged, prefix: new HarmonyMethod(SkipInRace_patch));
      }

      // Le pan audio suppose un ecran de 0..320 px : au-dela, il sort de [-1,1] et le
      // moteur audio leve. On patche les quatre Play(panX, volume) de la hierarchie
      // SFX plutot que CalculatePan, que le JIT inline dans ses appelants - un patche
      // sur la methode autonome ne toucherait pas les copies inlinees.
      Type[] sfxTypes = [typeof(SFX), typeof(SFXInstanced), typeof(SFXLooped), typeof(SFXVaried)];

      foreach (var sfxType in sfxTypes)
      {
        harmony.Patch(
            AccessTools.DeclaredMethod(sfxType, "Play", [typeof(float), typeof(float)]),
            prefix: new HarmonyMethod(Play_patch));
      }
    }

    /// <summary>Vrai pendant qu'une piste se charge ou se joue.</summary>
    internal static bool IsRaceActive()
    {
      Scene scene = Engine.Instance != null ? Engine.Instance.Scene : null;
      Session session = null;

      if (scene is LevelLoaderXML loader)
      {
        session = loader.Session;
      }
      else if (scene is Level level)
      {
        session = level.Session;
      }

      return IsRaceMode(session != null ? session.MatchSettings : null)
          && RaceLevelSystem.Current != null;
    }

    /// <summary>Source unique de verite : sommes-nous dans le mode course.</summary>
    internal static bool IsRaceMode(MatchSettings settings)
    {
      return settings != null
          && Race.Entry != null
          && settings.Mode == Race.Entry.Modes;
    }

    private static bool GetBitData_patch(ref string data, ref int width, ref int height)
    {
      if (IsRaceActive())
      {
        width = RaceLevelSystem.Current.Columns;
        height = RaceLevelSystem.Current.Rows;
      }

      return true;
    }

    // NB : le premier parametre de ReadCSVIntGrid s'appelle "csv" et non "data" ;
    // Harmony lie les parametres par nom, il doit donc correspondre.
    private static bool ReadCSVIntGrid_patch(ref string csv, ref int width, ref int height)
    {
      if (IsRaceActive())
      {
        width = RaceLevelSystem.Current.Columns;
        height = RaceLevelSystem.Current.Rows;
      }

      return true;
    }

    private static bool Tilemap_ctor_patch(ref int width, ref int height)
    {
      // Seules les planches de NIVEAU doivent grandir : celles des autres usages
      // gardent leur taille.
      if (IsRaceActive() && width == 320 && height == 240)
      {
        width = RaceLevelSystem.Current.WidthPixels;
        height = RaceLevelSystem.Current.HeightPixels;
      }

      return true;
    }

    /// <summary>
    /// Agrandit la planche de tuiles APRES coup, une fois les tuiles posees.
    ///
    /// Le patche du constructeur ne suffit pas : selon le chemin de chargement il ne
    /// passe pas, et l'on se retrouve avec des collisions justes sur toute la piste et
    /// des briques visibles seulement sur le premier ecran. Ici la scene est celle du
    /// niveau, sans ambiguite : on remplace la planche et l'on redessine, pour le prix
    /// d'un retuilage par manche.
    /// </summary>
    private static void TilesAdded_patch(Entity __instance)
    {
      try
      {
        if (!IsRaceActive())
        {
          return;
        }

        int wantedW = RaceLevelSystem.Current.WidthPixels;
        int wantedH = RaceLevelSystem.Current.HeightPixels;

        using var data = DynamicData.For(__instance);
        var tilemap = data.Get<Tilemap>("tilemap");

        if (tilemap == null || tilemap.Canvas == null)
        {
          return;
        }

        if (tilemap.Canvas.Width >= wantedW && tilemap.Canvas.Height >= wantedH)
        {
          return;
        }

        __instance.Remove(tilemap);
        var big = new Tilemap(wantedW, wantedH);
        __instance.Add(big);
        data.Set("tilemap", big);

        // LoadTiles est publique sur LevelTiles, privee sur LevelBGTiles : DynamicData
        // pour les deux, ce qui evite d'ecrire deux fois le meme code pour deux classes
        // sans ancetre commun utile.
        data.Invoke("LoadTiles", big);
      }
      catch (Exception e)
      {
        Logger.Error("RaceRenderPatches.TilesAdded_patch: " + e);
      }
    }

    private static bool SkipInRace_patch()
    {
      return !IsRaceActive();
    }

    /// <summary>
    /// Ramene le pan audio dans la fenetre visible.
    ///
    /// On corrige panX EN AMONT plutot que le pan final : le Play interne recalcule
    /// Lerp(-0.5, 0.5, panX / 320), donc en lui donnant le panX qui reproduit
    /// exactement le pan voulu, le resultat est garanti quel que soit l'inlining.
    /// </summary>
    private static void Play_patch(ref float panX)
    {
      if (!IsRaceActive())
      {
        return;
      }

      float cameraX = Engine.Instance.Scene is Level level ? level.Camera.X : 0f;
      float window = Engine.Instance.Screen != null ? Engine.Instance.Screen.Width : 320f;
      float pan = MathHelper.Lerp(-0.5f, 0.5f, (panX - cameraX) / window);

      panX = (MathHelper.Clamp(pan, -1f, 1f) + 0.5f) * 320f;
    }
  }
}
