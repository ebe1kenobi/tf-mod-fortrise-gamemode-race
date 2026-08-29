using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseRace
{
  /// <summary>
  /// Le grappin : ce que l'arc devient pendant une course.
  ///
  /// <b>Il remplace la fleche parce qu'une course n'a rien a tuer.</b> Le bouton de tir
  /// existe deja, l'archer vise deja en le maintenant, et le jeu appelle deja quelque
  /// chose au relachement : il ne reste qu'a changer ce qui part. Rien de neuf a
  /// apprendre, et l'ancien geste rend un nouveau service.
  ///
  /// <b>Un seul bouton, tenu.</b> On appuie : le fer part. On garde appuye : une fois
  /// accroche, la corde se rembobine toute seule. On relache : tout se lache, et l'on
  /// repart a la vitesse acquise - c'est tout l'interet, le grappin ne transporte pas,
  /// il LANCE.
  ///
  /// <b>Tenir vaut mieux que basculer</b>, et la difference n'est pas cosmetique. Avec
  /// un bouton qui bascule, il fallait le relacher pour lancer, puis le RETROUVER au bon
  /// moment pour se decrocher - deux gestes separes par une seconde de balancement, et
  /// c'est le second qu'on ratait. Tenu, le lancer et le decrochage sont les deux bouts
  /// du meme appui : on lache quand on veut partir, ce qui est exactement le moment ou
  /// l'on y pense.
  ///
  /// <b>Raccourcir la corde accelere, et ce n'est pas un bonus arbitraire.</b> Un
  /// pendule qu'on raccourcit garde son moment cinetique : la vitesse tangentielle
  /// monte comme l'inverse du rayon. On applique exactement cette regle - <c>v *=
  /// r0/r1</c> - plutot qu'une pousse forfaitaire. Le joueur qui tire sur sa corde au
  /// bas de son arc, quand il va le plus vite, gagne beaucoup ; celui qui tire n'importe
  /// quand gagne peu. La physique fait le dosage a notre place, et elle recompense le
  /// bon moment.
  /// </summary>
  public class RaceGrapple : Entity
  {
    /// <summary>Devant les archers : c'est ce qu'on suit des yeux quand il part.</summary>
    private const int DEPTH = -110;

    /// <summary>Vitesse du fer, en pixels par image.</summary>
    private const float FLY_SPEED = 8f;

    /// <summary>Portee maximale, en pixels. Au-dela il retombe.</summary>
    private const float REACH = 190f;

    /// <summary>Longueur minimale de la corde : en dessous, on est sur le point d'ancrage.</summary>
    private const float MIN_ROPE = 18f;

    /// <summary>Pixels de corde rembobines ou lachees par image.</summary>
    private const float REEL = 1.6f;

    /// <summary>
    /// Plafond du gain de vitesse par rembobinage, par image.
    ///
    /// La conservation du moment cinetique diverge quand le rayon tend vers zero :
    /// sans plafond, quelques images de rembobinage a bout de corde envoient l'archer a
    /// travers la carte. On borne donc le facteur, ce qui garde la regle honnete sur
    /// toute la plage utile et coupe seulement sa singularite.
    /// </summary>
    private const float MAX_GAIN = 1.06f;

    /// <summary>Vitesse au-dela de laquelle on ne gagne plus rien.</summary>
    private const float MAX_SWING = 7.5f;

    /// <summary>Les grappins en vol ou accroches, par archer.</summary>
    private static readonly Dictionary<int, RaceGrapple> live = new Dictionary<int, RaceGrapple>();

    private readonly Player owner;
    private readonly int ownerIndex;

    private Vector2 speed;
    private Vector2 anchor;
    private float rope;
    private bool hooked;
    private float travelled;

    private RaceGrapple(Player owner, float angle)
    {
      this.owner = owner;
      ownerIndex = owner.PlayerIndex;

      Position = owner.Position + new Vector2(0f, -4f);
      speed = Calc.AngleToVector(angle, FLY_SPEED);

      Depth = DEPTH;
      Collider = new Hitbox(2f, 2f, -1f, -1f);
      Collidable = false;
    }

    /// <summary>Un archer a-t-il un grappin en l'air ou plante ?</summary>
    public static bool Has(int playerIndex)
    {
      return live.TryGetValue(playerIndex, out RaceGrapple grapple)
          && grapple != null
          && grapple.Scene != null;
    }

    /// <summary>Efface tout. A appeler au DEBUT de chaque manche.</summary>
    public static void Reset()
    {
      // Monocle n'appelle ni Removed ni ne vide Scene en fin de manche : un registre
      // statique garde donc des grappins fantomes de la manche precedente, et le
      // premier tir de la suivante serait pris pour un decrochage.
      live.Clear();
    }

    /// <summary>
    /// L'appui : le fer part. Sans effet si un grappin est deja en l'air ou plante.
    /// </summary>
    public static void Fire(Player player)
    {
      if (player == null || player.Level == null || Has(player.PlayerIndex))
      {
        return;
      }

      var grapple = new RaceGrapple(player, player.AimDirection);

      live[player.PlayerIndex] = grapple;
      player.Level.Add(grapple);

      Sounds.char_dashR.Play(player.X, 1f);
    }

    /// <summary>
    /// Le maintien : une fois accroche, la corde se rembobine.
    ///
    /// <b>L'acceleration est ici, et elle n'est pas arbitraire.</b> Un pendule qu'on
    /// raccourcit garde son moment cinetique : la vitesse tangentielle monte comme
    /// l'inverse du rayon. On applique cette regle, bornee - la conservation diverge
    /// quand le rayon tend vers zero.
    ///
    /// Elle ne porte que sur la composante TANGENTIELLE : la radiale est deja annulee
    /// par la contrainte, et la multiplier reviendrait a tirer sur une corde tendue.
    /// </summary>
    public static void Hold(Player player)
    {
      if (player == null
          || !live.TryGetValue(player.PlayerIndex, out RaceGrapple grapple)
          || grapple == null || grapple.Scene == null || !grapple.hooked)
      {
        return;
      }

      float before = grapple.rope;

      grapple.rope = Math.Max(MIN_ROPE, grapple.rope - REEL * Engine.TimeMult);

      grapple.Accelerate(before / Math.Max(1f, grapple.rope));
    }

    /// <summary>Rend la main a l'archer, a la vitesse qu'il a.</summary>
    private void Release()
    {
      live.Remove(ownerIndex);
      RemoveSelf();

      Sounds.env_ballTouchJump.Play(X, 1f);
    }

    /// <summary>Le relachement : tout se lache, a la vitesse acquise.</summary>
    public static void Let(int playerIndex)
    {
      if (live.TryGetValue(playerIndex, out RaceGrapple grapple)
          && grapple != null && grapple.Scene != null)
      {
        grapple.Release();
      }
      else
      {
        live.Remove(playerIndex);
      }
    }

    public override void Update()
    {
      base.Update();

      // L'archer est mort, a fini, ou a quitte la scene : le grappin n'a plus de
      // proprietaire, et une corde tendue vers rien serait pire qu'aucune corde.
      if (owner == null || owner.Scene == null || owner.Dead)
      {
        live.Remove(ownerIndex);
        RemoveSelf();
        return;
      }

      // Accroche, il ne fait plus rien de lui-meme : c'est le MAINTIEN du bouton qui
      // rembobine, et la contrainte de corde qui tire l'archer.
      if (!hooked)
      {
        Fly();
      }
    }

    /// <summary>
    /// Le vol : un pixel a la fois, jusqu'a la pierre.
    ///
    /// Pas d'un seul bond. A huit pixels par image, un test unique traverserait une
    /// dalle d'une case sans la voir - et le grappin se planterait dans le vide de
    /// l'autre cote, ce qui donnerait une corde qui passe a travers un mur.
    /// </summary>
    private void Fly()
    {
      float distance = speed.Length() * Engine.TimeMult;
      Vector2 direction = speed.SafeNormalize(Vector2.UnitX);

      for (float step = 0f; step < distance; step += 1f)
      {
        Vector2 next = Position + direction;

        if (Solid(next))
        {
          Hook();
          return;
        }

        Position = next;
        travelled += 1f;

        if (travelled >= REACH)
        {
          live.Remove(ownerIndex);
          RemoveSelf();
          return;
        }
      }
    }

    private bool Solid(Vector2 at)
    {
      var level = Scene as Level;
      return level != null && level.CollideCheck(at, GameTags.Solid);
    }

    private void Hook()
    {
      hooked = true;
      anchor = Position;

      rope = Math.Max(MIN_ROPE, (owner.Position - anchor).Length());

      Sounds.env_arrowStick.Play(X, 1f);
    }

    /// <summary>Multiplie la vitesse tangentielle, sans jamais depasser le plafond.</summary>
    private void Accelerate(float factor)
    {
      if (factor <= 1f)
      {
        return;
      }

      factor = Math.Min(factor, MAX_GAIN);

      Vector2 radial = (owner.Position - anchor).SafeNormalize(Vector2.UnitY);
      Vector2 velocity = owner.Speed;

      float along = Vector2.Dot(velocity, radial);
      Vector2 tangent = velocity - radial * along;

      if (tangent.Length() >= MAX_SWING)
      {
        return;
      }

      owner.Speed = radial * along + tangent * factor;
    }

    /// <summary>
    /// La contrainte de corde, appliquee APRES que l'archer a bouge.
    ///
    /// C'est tout le pendule, et il tient en deux gestes : ramener l'archer sur le
    /// cercle quand il s'en eloigne, et lui retirer la vitesse qui l'en eloignait. Le
    /// balancement n'est pas simule, il TOMBE de la : la gravite du jeu tire vers le
    /// bas, la corde interdit de s'eloigner, et il ne reste qu'un arc de cercle.
    ///
    /// Appelee depuis un correctif sur Player.Update, et non depuis l'update de cette
    /// entite : l'ordre entre deux entites d'une meme scene ne nous appartient pas, et
    /// une contrainte appliquee avant le deplacement ne contraint rien.
    /// </summary>
    public static void Constrain(Player player)
    {
      if (player == null || !live.TryGetValue(player.PlayerIndex, out RaceGrapple grapple))
      {
        return;
      }

      if (grapple == null || grapple.Scene == null || !grapple.hooked)
      {
        return;
      }

      Vector2 offset = player.Position - grapple.anchor;
      float length = offset.Length();

      if (length <= grapple.rope || length < 0.01f)
      {
        return;
      }

      Vector2 direction = offset / length;

      // On DEPLACE l'archer plutot que de poser sa position : le deplacement du jeu
      // s'arrete sur les murs, une ecriture directe l'enfermerait dedans.
      Vector2 correction = direction * (grapple.rope - length);

      player.MoveH(correction.X, null);
      player.MoveV(correction.Y, null);

      // La vitesse qui EGREnait la corde disparait ; celle qui la detend est laissee,
      // sinon on ne pourrait plus revenir vers le point d'ancrage.
      float outward = Vector2.Dot(player.Speed, direction);

      if (outward > 0f)
      {
        player.Speed -= direction * outward;
      }
    }

    public override void Render()
    {
      base.Render();

      if (owner == null || owner.Scene == null)
      {
        return;
      }

      Vector2 from = owner.Position + new Vector2(0f, -4f);
      Vector2 to = hooked ? anchor : Position;

      // La corde prend la couleur de son archer : a huit sur un circuit, c'est le seul
      // moyen de savoir laquelle est la sienne.
      Color color = ArcherData.GetColorA(ownerIndex);

      Draw.Line(from, to, Color.Black, 3f);
      Draw.Line(from, to, color, 1f);

      Draw.Rect(to.X - 2f, to.Y - 2f, 4f, 4f, Color.Black);
      Draw.Rect(to.X - 1f, to.Y - 1f, 2f, 2f, hooked ? color : Color.White);
    }
  }
}
