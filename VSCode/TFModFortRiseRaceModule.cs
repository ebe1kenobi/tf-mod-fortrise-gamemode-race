using System;
using FortRise;
using Microsoft.Extensions.Logging;

namespace TFModFortRiseRace
{
  /// <summary>
  /// Course : le niveau est remplace par des couloirs paralleles, un par archer, et le
  /// premier a la ligne prend la manche.
  /// </summary>
  public class TFModFortRiseRaceModule : Mod
  {
    public static TFModFortRiseRaceModule Instance;

    private static Type[] Registerables = [
        typeof(Race),
    ];

    private static Type[] Hookables = [
        typeof(RaceRenderPatches),
        typeof(RaceWrapPatches),
        typeof(RacePlayerPatches),
    ];

    public static TFModFortRiseRaceSettings Settings =>
        Instance != null
            ? Instance.GetSettings<TFModFortRiseRaceSettings>()!
            : new TFModFortRiseRaceSettings();

    public TFModFortRiseRaceModule(IModContent content, IModuleContext context, ILogger logger)
        : base(content, context, logger)
    {
      Instance = this;
      TFModFortRiseRace.Logger.Init(logger);

      foreach (var registerable in Registerables)
      {
        // Une inscription qui echoue - une image manquante, par exemple - ne doit pas
        // empecher le JEU de demarrer. Le prix d'un mode absent est une ligne de
        // journal ; celui d'un jeu qui ne se lance plus est la soiree.
        try
        {
          registerable.GetMethod(nameof(IRegisterable.Register))!
              .Invoke(null, [content, context.Registry]);
        }
        catch (Exception e)
        {
          TFModFortRiseRace.Logger.Error(
              $"{registerable.Name} non inscrit : {e.InnerException?.Message ?? e.Message}");
        }
      }

      foreach (var hookable in Hookables)
      {
        try
        {
          hookable.GetMethod(nameof(IHookable.Load))!.Invoke(null, [context.Harmony]);
        }
        catch (Exception e)
        {
          TFModFortRiseRace.Logger.Error(
              $"{hookable.Name} non accroche : {e.InnerException?.Message ?? e.Message}");
        }
      }
    }

    public override ModuleSettings CreateSettings()
    {
      return new TFModFortRiseRaceSettings();
    }

    /// <summary>
    /// Ecrit les reglages sur disque tout de suite.
    ///
    /// FortRise ne les enregistre qu'en sortant du menu Options : une valeur changee
    /// juste avant de fermer le jeu resterait en memoire et serait perdue. SaveSettings
    /// est interne cote FortRise, d'ou la reflexion - le meme detour que les autres
    /// mods du depot.
    /// </summary>
    public static void SaveSettingsNow()
    {
      if (Instance == null)
      {
        return;
      }

      try
      {
        var method = typeof(Mod).GetMethod("SaveSettings",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        method?.Invoke(Instance, null);
      }
      catch (Exception e)
      {
        TFModFortRiseRace.Logger.Info("[Race] reglages non enregistres : " + e.Message);
      }
    }
  }
}
