using System;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseRace
{
  /// <summary>
  /// La ligne d'arrivee d'un couloir.
  ///
  /// **Une par couloir, et pas une bande commune.** Elles sont toutes a la meme
  /// colonne, donc a la meme distance : c'est ce qui rend le classement lisible sans
  /// rien expliquer. Une seule entite couvrant toute la hauteur reviendrait au meme
  /// pour le jeu, mais on ne saurait plus dire quel couloir a ete franchi, et le jour
  /// ou les couloirs n'auront plus la meme longueur, il faudrait tout reprendre.
  ///
  /// **Elle ne devient franchissable qu'au depart de la manche.** Les archers
  /// apparaissent geles a l'autre bout et rien ne peut la toucher avant, mais un
  /// pouvoir de teleportation, une fleche portante, un mod qui deplace - le jeu est
  /// plein de facons d'arriver trop tot.
  /// </summary>
  public class RaceGoal : Entity
  {
    /// <summary>Devant le decor, derriere les archers.</summary>
    private const int LAYER_DEPTH = -40;

    /// <summary>Cote d'un carreau du damier, en pixels.</summary>
    private const int CHECKER = 5;

    private readonly int lane;
    private readonly float height;

    private float phase;

    /// <summary>Appele avec le premier archer qui coupe la ligne.</summary>
    public Action<Player, int> OnCross;

    public RaceGoal(int lane, Vector2 position, float height)
    {
      this.lane = lane;
      this.height = height;

      Position = position;
      Collider = new Hitbox(RaceTrack.CELL, height, -RaceTrack.CELL / 2f, -height / 2f);
      Collidable = false;
      Depth = LAYER_DEPTH;
    }

    /// <summary>Ouvre la ligne. Appele au depart de la manche.</summary>
    public void Open()
    {
      Collidable = true;
    }

    public override void Update()
    {
      base.Update();

      phase += Engine.TimeMult;

      var arena = Scene as Level;

      if (!Collidable || arena == null)
      {
        return;
      }

      foreach (Entity entity in arena[GameTags.Player])
      {
        var player = entity as Player;

        if (player == null || player.Dead || !CollideCheck(player))
        {
          continue;
        }

        arena.ParticlesFG.Emit(Particles.NextLevelPortalEnter, 20, player.Position,
            new Vector2(5f, 8f));
        Sounds.sfx_darkWorldPortalEnter01.Play(X, 1f);

        OnCross?.Invoke(player, lane);
        break;
      }
    }

    public override void Render()
    {
      base.Render();

      float top = Y - height / 2f;
      float left = X - RaceTrack.CELL / 2f;

      // Un damier noir et blanc : c'est le signe universel de l'arrivee, et il se lit
      // meme dezoome, quand un texte ne serait plus qu'une tache.
      int rows = (int)Math.Ceiling(height / CHECKER);

      for (int row = 0; row < rows; row++)
      {
        for (int column = 0; column < 2; column++)
        {
          bool pale = (row + column) % 2 == 0;
          float cellHeight = Math.Min(CHECKER, top + height - (top + row * CHECKER));

          if (cellHeight <= 0f)
          {
            continue;
          }

          Draw.Rect(left + column * CHECKER, top + row * CHECKER, CHECKER, cellHeight,
              pale ? Color.White : Color.Black);
        }
      }

      // Un halo qui bat : sur une piste ou tout se ressemble, c'est ce qui dit de loin
      // que la fin est la.
      float glow = 0.25f + 0.2f * (float)Math.Abs(Math.Sin(phase * 0.06f));
      Draw.Rect(left - 1f, top, 1f, height, Color.Gold * glow);
      Draw.Rect(left + RaceTrack.CELL, top, 1f, height, Color.Gold * glow);
    }
  }
}
