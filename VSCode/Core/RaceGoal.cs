using System;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseRace
{
  /// <summary>
  /// La ligne d'arrivee, dessinee en travers du couloir du bas.
  ///
  /// <b>Une ligne, pas un vortex.</b> Le portail des autres modes AVALE : on disparait
  /// dedans, et le tour d'apres n'a plus de sens. Une ligne se franchit et se refranchit
  /// - c'est ce que demande un circuit - et surtout elle se voit de loin, ce qui permet
  /// de savoir combien il reste avant de boucler.
  ///
  /// <b>Elle ne compte que dans un SENS.</b> Sans cela, faire deux pas en arriere puis
  /// deux en avant devant la ligne suffirait a gagner la course.
  /// </summary>
  public class RaceFinishLine : Entity
  {
    /// <summary>Devant le decor, derriere les archers.</summary>
    private const int LAYER_DEPTH = -40;

    /// <summary>Cote d'un carreau du damier, en pixels.</summary>
    private const int CHECKER = 5;

    private readonly float height;
    private float phase;

    /// <summary>Appele quand un archer franchit la ligne dans le bon sens.</summary>
    public Action<Player> OnCross;

    public RaceFinishLine(Vector2 position, float height)
    {
      this.height = height;

      Position = position;
      Collider = new Hitbox(RaceTrack.CELL, height, -RaceTrack.CELL / 2f, -height / 2f);
      Collidable = false;
      Depth = LAYER_DEPTH;
    }

    /// <summary>Ouvre la ligne. Appelee au depart de la manche.</summary>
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

        // Vers la DROITE seulement : c'est le sens de la course sur la ligne droite du
        // bas. Un archer pousse en arriere par une boule, ou qui revient chercher un
        // raccourci, ne vole pas un tour au passage.
        if (player.Speed.X <= 0f)
        {
          continue;
        }

        OnCross?.Invoke(player);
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

      // Un halo qui bat : sur un circuit ou tout se ressemble, c'est ce qui dit de loin
      // ou est la ligne.
      float glow = 0.25f + 0.2f * (float)Math.Abs(Math.Sin(phase * 0.06f));
      Draw.Rect(left - 1f, top, 1f, height, Color.Gold * glow);
      Draw.Rect(left + RaceTrack.CELL, top, 1f, height, Color.Gold * glow);
    }
  }

  /// <summary>
  /// Le poste de controle, a l'oppose de la ligne.
  ///
  /// <b>Il n'existe que pour rendre le tour honnete.</b> Une ligne seule se franchit en
  /// boucle sur place : trois pas en arriere, trois en avant, et le compteur monte. Le
  /// poste s'arme au passage et se desarme au franchissement de la ligne, si bien qu'il
  /// faut avoir fait le tour ENTIER pour que le tour suivant compte.
  ///
  /// Il est volontairement discret : c'est une regle, pas un objectif. Un joueur ne doit
  /// pas avoir a y penser, seulement a courir.
  /// </summary>
  public class RaceCheckpoint : Entity
  {
    private const int LAYER_DEPTH = -35;

    private readonly float height;

    /// <summary>Appele avec l'archer qui passe le poste.</summary>
    public Action<Player> OnPass;

    public RaceCheckpoint(Vector2 position, float height)
    {
      this.height = height;

      Position = position;
      Collider = new Hitbox(RaceTrack.CELL, height, -RaceTrack.CELL / 2f, -height / 2f);
      Collidable = true;
      Depth = LAYER_DEPTH;
    }

    public override void Update()
    {
      base.Update();

      var arena = Scene as Level;

      if (arena == null)
      {
        return;
      }

      foreach (Entity entity in arena[GameTags.Player])
      {
        var player = entity as Player;

        if (player != null && !player.Dead && CollideCheck(player))
        {
          OnPass?.Invoke(player);
        }
      }
    }

    public override void Render()
    {
      base.Render();

      float top = Y - height / 2f;

      Draw.Rect(X - 1f, top, 2f, height, Color.White * 0.18f);
    }
  }
}
