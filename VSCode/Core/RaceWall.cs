using System;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseRace
{
  /// <summary>
  /// Le mur qui suit la camera : rester devant, ou finir dedans.
  ///
  /// **Il existe parce qu'une camera doit choisir.** Elle ne peut pas montrer a la fois
  /// celui qui mene et celui qui traine quand trois ecrans les separent : ou elle
  /// dezoome jusqu'a ce que les archers deviennent des points, ou elle abandonne le
  /// dernier hors champ - qui joue alors a l'aveugle. Le mur tranche : personne n'est
  /// jamais hors champ, parce que le bord de l'ecran POUSSE.
  ///
  /// **Il pousse avant de tuer.** Un archer rattrape est d'abord raccompagne vers
  /// l'avant ; il ne meurt que si la pierre du couloir l'empeche d'avancer, c'est-a-dire
  /// s'il est reste bloque contre un obstacle. La mort est donc toujours la conclusion
  /// d'une erreur qu'on a eu le temps de voir venir.
  ///
  /// **Il ne dessine que son bord.** Remplir tout ce qu'il y a derriere cacherait la
  /// piste que les retardataires sont en train de courir. On montre une arete qui
  /// grignote, et c'est bien assez menacant.
  /// </summary>
  public class RaceWall : Entity
  {
    /// <summary>Devant tout le reste du monde.</summary>
    private const int LAYER_DEPTH = -9000;

    /// <summary>Pixels d'avance donnes a l'archer quand le mur le rattrape.</summary>
    private const float NUDGE = 2f;

    private readonly float height;

    private float phase;

    /// <summary>Abscisse du bord, posee chaque image par la logique de manche.</summary>
    public float Edge;

    /// <summary>Faux tant que la manche n'a pas commence : le mur attend le depart.</summary>
    public bool Live;

    public RaceWall(float height)
    {
      this.height = height;
      Depth = LAYER_DEPTH;
    }

    public override void Update()
    {
      base.Update();

      phase += Engine.TimeMult;

      var arena = Scene as Level;

      if (!Live || arena == null)
      {
        return;
      }

      foreach (Entity entity in arena[GameTags.Player])
      {
        var player = entity as Player;

        if (player == null || player.Dead || player.X >= Edge)
        {
          continue;
        }

        player.X = Edge + NUDGE;

        // Pousse dans la pierre, il n'y a plus de sortie : on ne peut ni marcher ni
        // mourir dans un solide, et l'y laisser serait pire que la mort qu'on donne.
        if (player.CollideCheck(GameTags.Solid))
        {
          player.Hurt(DeathCause.Shock, player.Position, -1, null);
        }
      }
    }

    public override void Render()
    {
      base.Render();

      if (!Live)
      {
        return;
      }

      // L'arete, et quelques dents irregulieres qui mordent vers l'avant : le mur se
      // lit comme une chose vivante et non comme le bord de l'ecran.
      float pulse = 0.55f + 0.35f * (float)Math.Abs(Math.Sin(phase * 0.12f));

      Draw.Rect(Edge - 4f, 0f, 4f, height, Color.Black * 0.85f);
      Draw.Rect(Edge - 1f, 0f, 2f, height, Calc.HexToColor("FF3B3B") * pulse);

      for (float y = 0f; y < height; y += 12f)
      {
        float bite = 2f + 2f * (float)Math.Abs(Math.Sin((y + phase) * 0.25f));
        Draw.Rect(Edge, y, bite, 6f, Calc.HexToColor("FF3B3B") * (pulse * 0.5f));
      }
    }
  }
}
