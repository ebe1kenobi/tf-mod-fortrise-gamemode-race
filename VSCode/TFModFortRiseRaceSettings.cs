using FortRise;

namespace TFModFortRiseRace
{
  /// <summary>
  /// Les reglages de la course.
  ///
  /// Ils sont peu nombreux, et volontairement : la longueur et la densite suffisent a
  /// couvrir toute la gamme, de la course de trente secondes a la traversee. Le mur,
  /// lui, n'est pas un detail de confort mais un CHOIX DE JEU - avec lui la camera suit
  /// le meneur et les retardataires meurent ; sans lui elle cadre tout le monde et les
  /// archers retrecissent. Il n'y a pas de bonne reponse, d'ou le reglage.
  /// </summary>
  public class TFModFortRiseRaceSettings : ModuleSettings
  {
    /// <summary>Longueur de la piste, en ecrans de trente-deux cases.</summary>
    public int RaceLength { get; set; } = 10;

    /// <summary>Densite des obstacles, de zero (plat) a dix (encombre).</summary>
    public int RaceDensity { get; set; } = 5;

    /// <summary>Le meme trace pour tous les couloirs.</summary>
    public bool RaceIdenticalLanes { get; set; } = true;

    /// <summary>Le mur qui suit la camera et ecrase les retardataires.</summary>
    public bool RaceWall { get; set; } = true;

    public override void Create(ISettingsCreate settings)
    {
      settings.CreateNumber("track length (screens)", RaceLength,
          (x) => { RaceLength = x; TFModFortRiseRaceModule.SaveSettingsNow(); }, 2, 20);

      settings.CreateNumber("obstacle density", RaceDensity,
          (x) => { RaceDensity = x; TFModFortRiseRaceModule.SaveSettingsNow(); }, 0, 10);

      settings.CreateOnOff("identical lanes", RaceIdenticalLanes,
          (x) => { RaceIdenticalLanes = x; TFModFortRiseRaceModule.SaveSettingsNow(); });

      settings.CreateOnOff("chasing wall", RaceWall,
          (x) => { RaceWall = x; TFModFortRiseRaceModule.SaveSettingsNow(); });
    }
  }
}
