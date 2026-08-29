using System;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseRace
{
  /// <summary>
  /// La fleche du depart : de quel cote court-on ?
  ///
  /// <b>Le circuit ne le dit pas de lui-meme.</b> Un anneau est symetrique : au depart on
  /// voit un couloir qui s'en va a gauche et le meme qui s'en va a droite, et rien ne
  /// distingue le bon sens du mauvais. Les premiers essais partaient donc a l'envers,
  /// perdaient dix secondes, et decouvraient leur erreur en croisant les autres.
  ///
  /// <b>Elle ne dure que le temps du doute.</b> Une fleche permanente serait un decor de
  /// plus a ignorer ; celle-ci s'efface une fois lancee, quand la direction est devenue
  /// evidente parce qu'on a commence a courir.
  /// </summary>
  public class RaceStartArrow : Entity
  {
    /// <summary>Devant les archers, qui sont a -100.</summary>
    private const int LAYER_DEPTH = -1000;

    /// <summary>Images d'affichage avant de commencer a disparaitre.</summary>
    private const float HOLD = 150f;

    /// <summary>Images de disparition.</summary>
    private const float FADE = 40f;

    /// <summary>+1 vers la droite, -1 vers la gauche.</summary>
    private readonly int way;

    private float age;

    public RaceStartArrow(Vector2 position, int way)
    {
      this.way = way >= 0 ? 1 : -1;

      Position = position;
      Depth = LAYER_DEPTH;
    }

    public override void Update()
    {
      base.Update();

      age += Engine.TimeMult;

      if (age > HOLD + FADE)
      {
        RemoveSelf();
      }
    }

    public override void Render()
    {
      base.Render();

      float alpha = age <= HOLD ? 1f : Math.Max(0f, 1f - (age - HOLD) / FADE);

      if (alpha <= 0f)
      {
        return;
      }

      // Elle glisse dans le sens de la course. Un mouvement dit une direction bien mieux
      // qu'une forme immobile : l'oeil suit ce qui bouge avant de lire ce qui est dessine.
      float slide = (float)Math.Sin(age * 0.08f) * 4f * way;

      Color color = Color.Gold * alpha;

      // Trois chevrons, de plus en plus pales : les uns derriere les autres ils font une
      // trainee, et l'on voit d'ou l'on part autant que vers ou l'on va.
      for (int i = 0; i < 3; i++)
      {
        Chevron(X + slide + i * 11f * way, Y, color * (1f - i * 0.28f));
      }
    }

    /// <summary>Un chevron, trace au trait : le jeu n'a pas de sprite pour cela.</summary>
    private void Chevron(float x, float y, Color color)
    {
      const int ARM = 7;

      for (int i = 0; i < ARM; i++)
      {
        // Deux bras qui s'ecartent depuis la pointe, en escalier. Deux pixels
        // d'epaisseur, sans quoi le trait disparait des que la camera dezoome.
        Draw.Rect(x - i * way, y - i, 2f, 2f, color);
        Draw.Rect(x - i * way, y + i, 2f, 2f, color);
      }
    }
  }
}
