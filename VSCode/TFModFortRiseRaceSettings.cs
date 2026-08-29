using FortRise;

namespace TFModFortRiseRace
{
  /// <summary>
  /// Les reglages de la course.
  ///
  /// Ils decrivent une FORME - largeur, hauteur, epaisseur du couloir - plutot qu'une
  /// difficulte. C'est le propre d'un circuit : sa geometrie est le jeu. Un anneau large
  /// et fin se court a plat ; un anneau haut et epais devient une escalade ou le grappin
  /// fait toute la difference.
  ///
  /// La camera, elle, n'est pas un confort mais un CHOIX DE JEU. Cadrer tout le monde
  /// garde le groupe ensemble au prix d'archers qui retrecissent ; suivre le meneur
  /// garde des archers lisibles au prix de laisser les autres hors champ. Il n'y a pas
  /// de bonne reponse, d'ou le reglage.
  /// </summary>
  public class TFModFortRiseRaceSettings : ModuleSettings
  {
    /// <summary>Largeur du circuit, en ecrans de trente-deux cases.</summary>
    public int RaceWidth { get; set; } = 4;

    /// <summary>
    /// Hauteur du circuit, en RANGEES de dix pixels.
    ///
    /// En rangees et non en ecrans : l'unite d'ecran ne descendait pas sous
    /// quarante-huit rangees, et l'on veut pouvoir aller bien plus bas. Trente rangees
    /// font trois cents pixels - a peine plus qu'un ecran de haut, donc un anneau tres
    /// plat, ou les montants verticaux ne sont plus qu'une marche.
    /// </summary>
    public int RaceHeightRows { get; set; } = 30;

    /// <summary>Epaisseur du couloir de l'anneau, en cases.</summary>
    public int RaceThickness { get; set; } = 14;

    /// <summary>Densite des obstacles et des pieges, de zero (nu) a dix (encombre).</summary>
    public int RaceDensity { get; set; } = 5;

    /// <summary>
    /// Tours a boucler pour gagner.
    ///
    /// Un par defaut : c'est la course la plus courte qui ait un sens, et celle qu'on
    /// veut pour decouvrir un circuit. Les tours suivants ne changent pas le trace, ils
    /// changent la strategie - on apprend le circuit au premier et on l'attaque au
    /// second.
    /// </summary>
    public int RaceLaps { get; set; } = 1;

    /// <summary>
    /// Vitesse de la camera, en DIXIEMES de pixel par image.
    ///
    /// <b>C'est le vrai bouton de difficulte du mode.</b> La camera n'attend personne :
    /// elle avance a ce rythme-la, et courir consiste a ne pas se laisser rattraper par
    /// son bord. Dix dixiemes font un pixel par image, soit soixante par seconde - un
    /// peu moins qu'un archer au pas de course, donc tenable en restant attentif.
    /// </summary>
    public int RaceCameraSpeed { get; set; } = 10;

    /// <summary>
    /// Secondes collees au bord de l'ecran avant d'etre ecrase.
    ///
    /// La camera suit le MENEUR - ce n'est plus une option, c'est la regle du mode - donc
    /// l'ecran avance et pousse ceux qui trainent. Ce nombre dit combien de temps on
    /// peut resister a la poussee : court, il punit la moindre hesitation ; long, il
    /// laisse le temps de se rattraper apres une chute.
    /// </summary>
    public int RacePinSeconds { get; set; } = 3;

    /// <summary>
    /// Poser les coureurs sur la ligne droite du HAUT.
    ///
    /// <b>Un interrupteur d'observation, pas un choix de jeu</b>, et il est allume pour
    /// que la prochaine partie reponde a une question : les archers poses en bas, a 709
    /// pixels, se retrouvent a -8 avant la premiere image. Le couloir du haut tient
    /// entierement dans les 240 premiers pixels - la hauteur d'un ecran, et celle de la
    /// grille que le jeu batit quand il ignore qu'on lui en a demande une plus grande.
    ///
    /// L'essai a servi : depuis le haut comme depuis le bas, l'archer finissait a -8.
    /// Meme destination depuis deux departs, ce qui a montre que ce n'etait pas un
    /// deplacement mais une affectation - et de la, on a trouve
    /// <c>SpawnedInsideSolidCheck</c>. L'interrupteur reste, eteint : il coute une ligne
    /// et rend le meme service la prochaine fois.
    ///
    /// A garder eteint pour jouer : la ligne d'arrivee est en bas.
    /// </summary>
    public bool RaceStartOnTop { get; set; } = false;

    public override void Create(ISettingsCreate settings)
    {
      settings.CreateNumber("ring width (screens)", RaceWidth,
          (x) => { RaceWidth = x; TFModFortRiseRaceModule.SaveSettingsNow(); }, 2, 12);

      settings.CreateNumber("ring height (rows of 10px)", RaceHeightRows,
          (x) => { RaceHeightRows = x; TFModFortRiseRaceModule.SaveSettingsNow(); }, 20, 144);

      settings.CreateNumber("lane thickness (cells)", RaceThickness,
          (x) => { RaceThickness = x; TFModFortRiseRaceModule.SaveSettingsNow(); }, 6, 24);

      settings.CreateNumber("obstacle density", RaceDensity,
          (x) => { RaceDensity = x; TFModFortRiseRaceModule.SaveSettingsNow(); }, 0, 10);

      settings.CreateNumber("laps", RaceLaps,
          (x) => { RaceLaps = x; TFModFortRiseRaceModule.SaveSettingsNow(); }, 1, 20);

      settings.CreateNumber("camera speed (tenths of px/frame)", RaceCameraSpeed,
          (x) => { RaceCameraSpeed = x; TFModFortRiseRaceModule.SaveSettingsNow(); }, 1, 40);

      settings.CreateNumber("seconds pinned before crushed", RacePinSeconds,
          (x) => { RacePinSeconds = x; TFModFortRiseRaceModule.SaveSettingsNow(); }, 1, 15);

      settings.CreateOnOff("start on the top straight (test)", RaceStartOnTop,
          (x) => { RaceStartOnTop = x; TFModFortRiseRaceModule.SaveSettingsNow(); });
    }
  }
}
