using System;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseRace
{
  /// <summary>
  /// La bande de progression, en haut de l'ecran.
  ///
  /// **Elle existe parce que la piste ne tient pas dans la vue.** On voit son propre
  /// archer et ses voisins immediats, jamais la course entiere : sans cette bande, on
  /// ne sait ni de combien on mene, ni de combien on est mene, et une course dont on
  /// ignore le classement n'est plus qu'une course contre un decor.
  ///
  /// **Elle donne la POSITION, pas le temps.** Le chronometre n'a de sens qu'a
  /// l'arrivee ; pendant la course, la seule question est de savoir qui est devant.
  /// Chaque archer y est un jeton de sa couleur, et l'ordre des jetons est l'ordre de
  /// la course - rien a lire, rien a convertir.
  /// </summary>
  public class RaceHud : Entity
  {
    /// <summary>
    /// La couche du HUD du jeu : elle se dessine en coordonnees d'ecran.
    ///
    /// <b>TROIS, et surtout pas un.</b> Un Level ne declare que les couches -3, 0, 2, 3,
    /// 4 et 10 ; <c>Scene.Add</c> indexe ce dictionnaire SANS garde, et une couche
    /// inexistante y leve un KeyNotFoundException.
    /// </summary>
    private const int LAYER = 3;

    private const float BAR_Y = 12f;
    private const float BAR_MARGIN = 20f;
    private const float TOKEN = 5f;

    private readonly RaceRoundLogic logic;

    private float phase;

    public RaceHud(RaceRoundLogic logic) : base(LAYER)
    {
      this.logic = logic;
      Depth = -100000;
    }

    public override void Update()
    {
      base.Update();
      phase += Engine.TimeMult;
    }

    private static float ScreenWidth => Engine.Instance != null && Engine.Instance.Screen != null
        ? Engine.Instance.Screen.Width
        : 320f;

    /// <summary>Minutes et secondes au dixieme : c'est a ce grain qu'on se compare.</summary>
    private static string Clock(float seconds)
    {
      int minutes = (int)(seconds / 60f);
      float rest = seconds - minutes * 60f;

      return minutes > 0 ? $"{minutes}:{rest:00.0}" : $"{rest:0.0}";
    }

    private static string Place(int rank)
    {
      switch (rank)
      {
        case 1: return "1ST";
        case 2: return "2ND";
        case 3: return "3RD";
        default: return rank + "TH";
      }
    }

    public override void Render()
    {
      base.Render();

      try
      {
        Bar();

        if (logic.Over)
        {
          Results();
        }
      }
      catch (Exception e)
      {
        Logger.Error("RaceHud.Render: " + e.Message);
      }
    }

    private void Bar()
    {
      float left = BAR_MARGIN;
      float right = ScreenWidth - BAR_MARGIN;

      Draw.Rect(left, BAR_Y, right - left, 1f, Color.White * 0.25f);

      // Le damier de l'arrivee, en petit, au bout de la bande : c'est le meme signe
      // qu'au bout de la piste, donc rien de nouveau a apprendre.
      for (int i = 0; i < 4; i++)
      {
        Draw.Rect(right - 2f, BAR_Y - 4f + i * 2f, 2f, 2f, i % 2 == 0 ? Color.White : Color.Black);
      }

      // Les traits de tour : la bande couvre TOUTE la course, pas un tour, sinon on ne
      // saurait pas qui a un tour d'avance.
      for (int lap = 1; lap < logic.Target; lap++)
      {
        float x = MathHelper.Lerp(left, right, lap / (float)logic.Target);
        Draw.Rect(x, BAR_Y - 3f, 1f, 7f, Color.White * 0.35f);
      }

      int slot = 0;

      for (int i = 0; i < TFGame.Players.Length; i++)
      {
        if (!logic.Racing(i))
        {
          continue;
        }

        float x = MathHelper.Lerp(left, right - 3f, logic.Progress(i) / logic.Target);
        Color color = ArcherData.GetColorA(i);

        int rank = logic.Rank(i);

        // Les jetons sont EMPILES et non poses a la meme hauteur : sur un circuit
        // partage, deux coureurs au coude a coude ont le meme avancement, et deux
        // jetons superposes ne disent plus qu'ils sont deux.
        float y = BAR_Y - TOKEN / 2f + (slot - 1.5f) * 1.6f;
        slot++;

        Draw.Rect(x - 1f, y - 1f, TOKEN + 2f, TOKEN + 2f, Color.Black);
        Draw.Rect(x, y, TOKEN, TOKEN, logic.Gone(i) ? color * 0.4f : color);

        if (rank > 0)
        {
          Draw.OutlineTextCentered(TFGame.Font, rank.ToString(),
              new Vector2(x + TOKEN / 2f, BAR_Y - 10f), color, 1f);
        }
      }

      if (logic.Target > 1)
      {
        Draw.TextCentered(TFGame.Font, "LAP " + (Leader() + 1) + "/" + logic.Target,
            new Vector2(ScreenWidth / 2f, BAR_Y + 8f), Color.White * 0.6f);
      }
    }

    /// <summary>Tours boucles par celui qui en a le plus. Sert au libelle du tour.</summary>
    private int Leader()
    {
      int best = 0;

      for (int i = 0; i < TFGame.Players.Length; i++)
      {
        if (logic.Racing(i) && logic.Laps(i) > best)
        {
          best = logic.Laps(i);
        }
      }

      return Math.Min(best, logic.Target - 1);
    }

    private void Results()
    {
      float middle = ScreenWidth / 2f;

      // Un battement leger : l'ecran de classement arrive au milieu de l'action, et il
      // faut qu'on le remarque sans qu'il masque la fin de la course.
      float wobble = 2f + 0.1f * (float)Math.Abs(Math.Sin(phase * 0.12f));

      Draw.OutlineTextCentered(TFGame.Font, "FINISH", new Vector2(middle, 34f),
          Calc.HexToColor("FFEC5E"), wobble);

      float y = 54f;

      for (int place = 1; place <= TFGame.Players.Length; place++)
      {
        for (int i = 0; i < TFGame.Players.Length; i++)
        {
          if (logic.Rank(i) != place)
          {
            continue;
          }

          Draw.OutlineTextCentered(TFGame.Font,
              Place(place) + "   " + Clock(logic.TimeOf(i)),
              new Vector2(middle, y), ArcherData.GetColorA(i), 1f);

          y += 12f;
        }
      }

      // Ceux qui ne sont pas arrives : ils comptent aussi, et le taire donnerait
      // l'impression qu'ils n'ont pas couru.
      for (int i = 0; i < TFGame.Players.Length; i++)
      {
        if (!logic.Racing(i) || logic.Rank(i) > 0)
        {
          continue;
        }

        Draw.OutlineTextCentered(TFGame.Font, "OUT", new Vector2(middle, y),
            ArcherData.GetColorA(i) * 0.6f, 1f);

        y += 12f;
      }
    }
  }
}
