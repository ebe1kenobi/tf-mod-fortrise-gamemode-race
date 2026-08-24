using System;
using System.Xml;
using Monocle;
using MonoMod.Utils;
using TowerFall;

namespace TFModFortRiseRace
{
  /// <summary>
  /// Le niveau de la course : engendre, jamais lu sur disque.
  ///
  /// **Il remplace la salle du jeu au lieu de s'y ajouter.** Une course a besoin d'un
  /// terrain long et regulier ; aucune salle de versus ne l'est, et en bricoler une
  /// reviendrait a se battre contre son dessin. Le systeme de niveau est le point ou le
  /// jeu demande "quel terrain pour la manche suivante" - c'est donc la, et nulle part
  /// ailleurs, qu'on repond autre chose.
  ///
  /// **Procedural rend faux.** Ce mot ne veut pas dire "engendre" mais "remplis-moi de
  /// geometrie aleatoire" : les generateurs du jeu ont 32x24 code en dur et se
  /// perdraient sur une piste de trois cents colonnes. Notre geometrie est deja la.
  /// </summary>
  public class RaceLevelSystem : VersusLevelSystem
  {
    /// <summary>Le trace de la manche en cours. Lu par la logique et les patches.</summary>
    public static RaceTrack.Plan Current;

    public RaceLevelSystem(VersusTowerData tower) : base(tower)
    {
    }

    public override bool Procedural
    {
      get { return false; }
    }

    public override XmlElement GetNextRoundLevel(MatchSettings matchSettings, int roundIndex,
        out int randomSeed)
    {
      randomSeed = 0;

      try
      {
        int lanes = Racers();

        Current = RaceTrack.Build(
            lanes,
            TFModFortRiseRaceModule.Settings.RaceLength,
            TFModFortRiseRaceModule.Settings.RaceDensity,
            TFModFortRiseRaceModule.Settings.RaceIdenticalLanes);

        RememberSourceLevel(matchSettings);

        Logger.Info($"[Race] {lanes} couloirs, {Current.Columns}x{Current.Rows} cases");

        return Build(Current);
      }
      catch (Exception e)
      {
        Logger.Error("RaceLevelSystem.GetNextRoundLevel: " + e);

        // Repli sur une salle ordinaire : le mode sera bancal, mais la soiree
        // continue. Un mode de jeu qui ne rend PAS de niveau fait tomber le jeu.
        return base.GetNextRoundLevel(matchSettings, roundIndex, out randomSeed);
      }
    }

    /// <summary>Archers en lice, donc couloirs a tracer.</summary>
    private static int Racers()
    {
      int count = 0;

      for (int i = 0; i < TFGame.Players.Length; i++)
      {
        if (TFGame.Players[i])
        {
          count++;
        }
      }

      return Math.Max(1, count);
    }

    /// <summary>
    /// Retient un vrai fichier de niveau comme "dernier charge".
    ///
    /// FortRise relit ce champ prive a chaque chargement de niveau modde et s'en sert
    /// comme cle de dictionnaire : laisse a null par une surcharge qui n'appelle jamais
    /// la version d'origine, il fait tomber le chargement sur un
    /// ArgumentNullException. Notre piste n'existant dans aucun fichier, on retient
    /// celui de la tour choisie.
    /// </summary>
    private void RememberSourceLevel(MatchSettings matchSettings)
    {
      try
      {
        var paths = VersusTowerData.GetLevels(matchSettings);

        if (paths == null || paths.Count == 0)
        {
          return;
        }

        using var data = DynamicData.For(this);
        data.Set("lastLevel", paths[0]);
      }
      catch (Exception e)
      {
        Logger.Error("RaceLevelSystem.RememberSourceLevel: " + e.Message);
      }
    }

    private static XmlElement Build(RaceTrack.Plan plan)
    {
      var doc = new XmlDocument();
      XmlElement level = doc.CreateElement("level");

      // Les dimensions ANNONCEES sont les vraies. Le chargeur large de WiderSet
      // n'elargit que ce qui se declare en 320 pixels ; en annoncant nos trois mille,
      // on est lu tel qu'on s'est dessine.
      level.SetAttribute("width", plan.WidthPixels.ToString());
      level.SetAttribute("height", plan.HeightPixels.ToString());
      level.SetAttribute("Darkness", "0");
      level.SetAttribute("WrapMode", "Both");
      level.SetAttribute("CanUnlockMoonstone", "False");
      level.SetAttribute("CanUnlockPurple", "False");

      XmlElement entities = doc.CreateElement("Entities");
      int id = 0;

      // Des points d'apparition, un par couloir, meme si la manche place elle-meme ses
      // coureurs : le jeu en cherche ailleurs que dans notre code - la sequence de
      // debut de manche, par exemple - et un niveau qui n'en declare aucun est un
      // niveau ou quelque chose finira par chercher dans une liste vide.
      for (int lane = 0; lane < plan.Lanes; lane++)
      {
        XmlElement point = doc.CreateElement("PlayerSpawn");
        point.SetAttribute("id", (id++).ToString());
        point.SetAttribute("x", ((int)plan.SpawnX()).ToString());
        point.SetAttribute("y", ((int)plan.SpawnY(lane)).ToString());
        entities.AppendChild(point);
      }

      XmlElement solids = doc.CreateElement("Solids");
      solids.SetAttribute("exportMode", "Bitstring");
      solids.InnerText = RaceTrack.Bits(plan.Solids);

      XmlElement bg = doc.CreateElement("BG");
      bg.SetAttribute("exportMode", "Bitstring");
      bg.InnerText = RaceTrack.EmptyBits(plan);

      // Les deux grilles de tuiles, VIDES mais PRESENTES : le chargeur ecrit
      // XML["BGTiles"].InnerText sans garde, et l'element absent est un
      // NullReferenceException juste apres la lecture des bits. Vides, elles laissent
      // le jeu poser ses propres tuiles a partir des solides.
      XmlElement solidTiles = doc.CreateElement("SolidTiles");
      solidTiles.SetAttribute("exportMode", "CSV");
      solidTiles.InnerText = "";

      XmlElement bgTiles = doc.CreateElement("BGTiles");
      bgTiles.SetAttribute("exportMode", "CSV");
      bgTiles.InnerText = "";

      level.AppendChild(entities);
      level.AppendChild(solids);
      level.AppendChild(solidTiles);
      level.AppendChild(bg);
      level.AppendChild(bgTiles);
      doc.AppendChild(level);

      return level;
    }
  }
}
