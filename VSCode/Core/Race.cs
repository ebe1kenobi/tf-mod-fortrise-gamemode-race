using FortRise;
using Microsoft.Xna.Framework;
using TowerFall;

namespace TFModFortRiseRace
{
  /// <summary>
  /// RACE : une piste, un couloir par archer, et la ligne au bout.
  ///
  /// **Personne ne peut toucher personne, et c'est le sujet.** Tout le versus de
  /// TowerFall repose sur la menace des autres ; ici elle disparait, et il ne reste que
  /// le deplacement - sauter, glisser au mur, esquiver au bon moment. Ce sont les
  /// gestes qu'on apprend sans jamais les mesurer, parce qu'ils sont toujours noyes
  /// dans un combat.
  ///
  /// **Il se joue aussi seul.** Une piste et un chronometre suffisent : c'est le seul
  /// mode du depot ou l'absence d'adversaire ne retire rien aux regles.
  /// </summary>
  public class Race : IVersusGameMode, IRegisterable
  {
    private static ISubtextureEntry icon = null!;

    public static IVersusGameModeEntry Entry { get; private set; } = null!;

    public string Name => "Race";
    public Color NameColor => Color.Aquamarine;
    public ISubtextureEntry Icon => icon;
    public bool IsTeamMode => false;

    /// <summary>
    /// Un seul archer suffit.
    ///
    /// C'est ce nombre, et non un quelconque reglage, qui decide si le mode apparait
    /// jouable dans le menu : le jeu le compare aux manettes branchees.
    /// </summary>
    public int GetMinimumPlayers(MatchSettings matchSettings)
    {
      return 1;
    }

    public static void Register(IModContent content, IModRegistry registry)
    {
      icon = registry.Subtextures.RegisterTexture(
          content.Root.GetRelativePath("Content/Atlas/gamemode.png"));

      Entry = registry.GameModes.RegisterVersusGameMode(new Race());
    }

    /// <summary>
    /// Remplace le systeme de niveau juste avant le chargement.
    ///
    /// C'est le seul point ou l'on peut le faire : apres, le chargeur a deja demande
    /// son terrain a la tour choisie.
    /// </summary>
    public void OnStartGame(Session session)
    {
      if (session.MatchSettings.LevelSystem is VersusLevelSystem versus)
      {
        session.MatchSettings.LevelSystem = new RaceLevelSystem(versus.VersusTowerData);
      }
    }

    public RoundLogic OnCreateRoundLogic(Session session)
    {
      return new RaceRoundLogic(session);
    }
  }
}
