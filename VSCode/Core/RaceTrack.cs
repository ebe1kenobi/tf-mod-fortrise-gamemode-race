using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Xna.Framework;
using Monocle;

namespace TFModFortRiseRace
{
  /// <summary>
  /// La piste : un CIRCUIT ferme, partage par tous les coureurs.
  ///
  /// <b>Les couloirs etanches ont disparu, et c'est un changement de nature.</b> Un
  /// couloir par archer garantissait l'equite au prix de la course elle-meme : on
  /// courait cote a cote sans jamais se croiser, chacun sur son rail. Ici il n'y a
  /// qu'un espace, et se doubler veut dire choisir un passage que l'autre n'a pas pris.
  ///
  /// <b>Un anneau plutot qu'une ligne droite.</b> Une ligne a une fin, donc une longueur
  /// a regler et une camera qui finit par abandonner les derniers ; un anneau se
  /// reparcourt, ce qui donne les TOURS, et ramene toujours les coureurs les uns vers
  /// les autres. Les deux montants verticaux sont ce qui rend le grappin necessaire :
  /// sans lui on les monte a la peine, avec lui on les avale.
  ///
  /// <b>Le trace est le meme pour tout le monde, il n'a donc plus a etre recopie.</b>
  /// L'ancienne question - "le meme obstacle dans chaque couloir ?" - ne se pose plus :
  /// il n'y a qu'un couloir, et il est a tout le monde.
  /// </summary>
  public static class RaceTrack
  {
    /// <summary>Cote d'une case, en pixels. C'est la grille du jeu.</summary>
    public const int CELL = 10;

    /// <summary>Colonnes d'un "ecran" de largeur. C'est l'unite du reglage.</summary>
    public const int SCREEN_COLS = 32;

    /// <summary>Rangees d'un "ecran" de hauteur.</summary>
    public const int SCREEN_ROWS = 24;

    /// <summary>
    /// Pixels entre la position d'un archer et ses PIEDS.
    ///
    /// Son collider est <c>WrapHitbox(8, 14, -4, -6)</c> : la boite s'etend de Y-6 a
    /// Y+8. Poser un archer "sur" une case en lui donnant l'ordonnee de cette case
    /// l'enfonce donc de huit pixels dans ce qu'il y a en dessous.
    /// </summary>
    public const int FEET = 8;

    /// <summary>Ce qu'on pose dans le couloir pour gener sans bloquer.</summary>
    public enum HazardKind
    {
      /// <summary>De la boue : on y avance au ralenti.</summary>
      Mud,

      /// <summary>Des braises : elles brulent et font sauter malgre soi.</summary>
      Coals,

      /// <summary>Une boule a pointes qui balaie le couloir.</summary>
      Ball,
    }

    /// <summary>Un piege pose sur le circuit, tel que le niveau l'ecrira.</summary>
    public class Hazard
    {
      public HazardKind Kind;

      /// <summary>Coin haut-gauche, en pixels.</summary>
      public int X;
      public int Y;

      /// <summary>Largeur en pixels, pour les bandes au sol.</summary>
      public int Width;

      /// <summary>Point d'accroche, en pixels, pour la boule.</summary>
      public int PivotX;
      public int PivotY;
    }

    /// <summary>Le trace d'une course, tel que le niveau et la manche le lisent.</summary>
    public class Plan
    {
      public int Columns;
      public int Rows;

      /// <summary>Epaisseur du couloir de l'anneau, en cases.</summary>
      public int Thickness;

      /// <summary>Cases pleines. Indexation [rangee][colonne].</summary>
      public bool[][] Solids;

      public readonly List<Hazard> Hazards = new List<Hazard>();

      /// <summary>Colonne de la ligne d'arrivee, sur la ligne droite du BAS.</summary>
      public int FinishColumn;

      /// <summary>Colonne du poste de controle, sur la ligne droite du HAUT.</summary>
      public int CheckColumn;

      public int WidthPixels => Columns * CELL;
      public int HeightPixels => Rows * CELL;

      /// <summary>Rangee du sol de la ligne droite du bas (premiere case pleine).</summary>
      public int BottomFloorRow => Rows - 1;

      /// <summary>Rangee du sol de la ligne droite du haut : le dessus du bloc central.</summary>
      public int TopFloorRow => 1 + Thickness;

      /// <summary>
      /// Ou les coureurs se placent : sur le sol du bas, JUSTE AVANT la ligne.
      ///
      /// Avant et non apres : la course commence en franchissant la ligne, et l'on veut
      /// que le premier franchissement soit celui du depart - pas un tour vole.
      /// </summary>
      /// <summary>
      /// Vrai pour poser les coureurs sur la ligne droite du HAUT plutot que du bas.
      ///
      /// <b>C'est un interrupteur d'observation, pas un choix de jeu.</b> Les archers
      /// poses en bas, a 709 pixels, se retrouvent a -8 avant la premiere image. Le
      /// couloir du haut, lui, tient entierement dans les 240 premiers pixels - la
      /// hauteur d'un ecran, et la hauteur de la grille que le jeu batit quand il ne
      /// sait pas qu'on lui en a demande une plus grande. Si les archers s'y comportent
      /// normalement, la cause est dessus ; s'ils sautent aussi, elle est ailleurs.
      /// </summary>
      public bool StartOnTop;

      public Vector2 StartAt(int index, int total)
      {
        // Etales sur quelques cases, tous a la meme distance de la ligne a une case
        // pres : la position de depart ne doit avantager personne de facon lisible.
        int spread = Math.Max(1, total);
        int column = FinishColumn - 3 - index % spread;

        if (column < Thickness + 2)
        {
          column = Thickness + 2;
        }

        // Le sol du couloir du haut est le DESSUS du bloc central ; celui du bas est le
        // mur d'enceinte.
        int floorRow = StartOnTop ? TopFloorRow : BottomFloorRow;

        // **La position d'un archer n'est PAS a ses pieds**, et c'est ce qui l'enfoncait
        // dans le sol. Son collider est WrapHitbox(8, 14, -4, -6) : la boite va de Y-6 a
        // Y+8, donc les pieds sont HUIT pixels sous la position. Pose sur la derniere
        // case libre, l'archer avait les pieds une case plus bas - dans la pierre.
        //
        // C'est aussi l'explication du fameux -8. Quand le jeu trouvait l'archer dans le
        // solide, son secours calait la boite sur le sommet du solide touche ; ce solide
        // etant LevelTiles, qui couvre tout le circuit, ce sommet valait zero - et la
        // position devenait 0 - 8. Le nombre ne sortait de nulle part : c'etait
        // exactement le decalage de la boite.
        return new Vector2(column * CELL + CELL / 2f, floorRow * CELL - FEET);
      }

      /// <summary>Le milieu du couloir du bas, en pixels : la hauteur de la ligne.</summary>
      public float BottomLaneMiddle => (Rows - 1 - Thickness / 2f) * CELL;

      public float TopLaneMiddle => (1 + Thickness / 2f) * CELL;

      /// <summary>Hauteur d'un couloir, en pixels.</summary>
      public float LaneHeight => Thickness * CELL;

      /// <summary>Milieu du couloir de gauche, en pixels.</summary>
      public float LeftLaneMiddle => (1 + Thickness / 2f) * CELL;

      /// <summary>Milieu du couloir de droite, en pixels.</summary>
      public float RightLaneMiddle => (Columns - 1 - Thickness / 2f) * CELL;

      /// <summary>
      /// Longueur du tour, mesuree sur la ligne mediane du couloir.
      ///
      /// C'est le chemin que suit la CAMERA : elle avance dessus a vitesse constante,
      /// sans se soucier de qui court ou. Le prendre au milieu du couloir plutot que sur
      /// un bord evite qu'elle rase la pierre dans les virages.
      /// </summary>
      public float LoopLength => 2f * (RightLaneMiddle - LeftLaneMiddle)
                               + 2f * (BottomLaneMiddle - TopLaneMiddle);

      /// <summary>
      /// Le point du tour a cette distance de la ligne de depart.
      ///
      /// Le tour est parcouru dans le SENS DE LA COURSE : la ligne droite du bas vers la
      /// droite, le montant de droite vers le haut, la ligne du haut vers la gauche, le
      /// montant de gauche vers le bas. C'est l'ordre dans lequel un coureur les
      /// rencontre, et la camera doit rencontrer les memes dans le meme ordre.
      /// </summary>
      public Vector2 LoopPoint(float distance)
      {
        float left = LeftLaneMiddle;
        float right = RightLaneMiddle;
        float top = TopLaneMiddle;
        float bottom = BottomLaneMiddle;

        float width = right - left;
        float height = bottom - top;

        float start = FinishColumn * CELL;

        // On repart de la ligne de depart, donc d'un point deja engage sur la ligne
        // droite du bas.
        float s = distance + (start - left);
        float loop = LoopLength;

        if (loop <= 0f)
        {
          return new Vector2(start, bottom);
        }

        s -= (float)Math.Floor(s / loop) * loop;

        if (s < width)
        {
          return new Vector2(left + s, bottom);
        }

        s -= width;

        if (s < height)
        {
          return new Vector2(right, bottom - s);
        }

        s -= height;

        if (s < width)
        {
          return new Vector2(right - s, top);
        }

        s -= width;

        return new Vector2(left, top + s);
      }

      /// <summary>Vrai si cette case appartient au couloir de l'anneau.</summary>
      public bool InLane(int row, int column)
      {
        if (row < 1 || column < 1 || row > Rows - 2 || column > Columns - 2)
        {
          return false;
        }

        return row < 1 + Thickness
            || row >= Rows - 1 - Thickness
            || column < 1 + Thickness
            || column >= Columns - 1 - Thickness;
      }
    }

    /// <summary>
    /// Construit le circuit.
    /// </summary>
    /// <param name="widthScreens">Largeur de l'anneau, en ecrans.</param>
    /// <param name="heightRows">
    /// Hauteur de l'anneau, en RANGEES de dix pixels.
    ///
    /// En rangees et non en ecrans : l'unite d'ecran ne descendait pas en dessous de
    /// quarante-huit rangees, alors que la question du moment se pose justement sur des
    /// hauteurs plus fines - trente rangees font trois cents pixels, un peu plus qu'un
    /// ecran.
    /// </param>
    /// <param name="thickness">Epaisseur du couloir, en cases.</param>
    /// <param name="density">Densite des obstacles et des pieges, de 0 a 10.</param>
    public static Plan Build(int widthScreens, int heightRows, int thickness, int density,
        bool startOnTop = false)
    {
      widthScreens = Math.Max(2, Math.Min(12, widthScreens));
      heightRows = Math.Max(20, Math.Min(144, heightRows));

      var plan = new Plan
      {
        Columns = widthScreens * SCREEN_COLS,
        Rows = heightRows,
      };

      // L'epaisseur doit laisser un bloc central : deux couloirs qui se rejoignent au
      // milieu ne feraient plus un anneau mais une salle.
      int maxThickness = Math.Min(plan.Columns, plan.Rows) / 2 - 4;
      plan.Thickness = Math.Max(6, Math.Min(thickness, maxThickness));

      plan.Solids = NewGrid(plan.Rows, plan.Columns);

      // On part du PLEIN et l'on creuse. Ainsi aucun bord ne peut etre oublie : tout ce
      // qui n'a pas ete creuse est un mur, y compris le pourtour et le bloc central.
      Fill(plan.Solids, true);
      CarveRing(plan);

      bool narrowed = NarrowClimbs(plan);

      // La ligne d'arrivee au quart de la ligne droite du bas, le poste de controle a
      // l'oppose. Ils doivent etre EN FACE l'un de l'autre : c'est ce qui garantit qu'un
      // tour compte un vrai tour, et non un aller-retour devant la ligne.
      plan.FinishColumn = plan.Columns / 4;
      plan.CheckColumn = plan.Columns - plan.Columns / 4;

      plan.StartOnTop = startOnTop;

      Routes(plan, density);

      // **Pas de prises dans un puits etroit, et c'est voulu.** Elles y seraient des
      // obstacles : quatre cases de large ne laissent pas la place de contourner une
      // dalle, et le saut mural n'a besoin de rien d'autre que des deux parois.
      if (!narrowed)
      {
        Ladders(plan);
      }
      Hazards(plan, density);

      ClearStart(plan);

      return plan;
    }

    /// <summary>
    /// Largeur du puits de montee, en cases.
    ///
    /// <b>Bien plus etroit que les lignes droites, et c'est necessaire.</b> A quatorze
    /// cases - cent quarante pixels - les deux parois sont trop ecartees pour se renvoyer
    /// de l'une a l'autre : la montee ne tenait plus qu'aux prises, donc a un saut precis
    /// repete quatorze fois, et rater le dernier faisait tout recommencer. Quarante
    /// pixels tiennent dans un saut mural, ce qui rend le puits montable au geste plutot
    /// qu'a la precision - le grappin restant la ligne rapide.
    /// </summary>
    private const int CLIMB_WIDTH = 4;

    /// <summary>
    /// Cases laissees libres en bas du puits, pour y entrer en courant.
    ///
    /// Sans elles le mur du puits descend jusqu'au sol et barre la ligne droite : on
    /// arrive a fond dans le virage et l'on s'arrete net contre une paroi.
    /// </summary>
    private const int CLIMB_MOUTH = 4;

    /// <summary>
    /// Resserre les deux bouts de l'anneau en puits etroits.
    ///
    /// On mure APRES avoir creuse l'anneau plutot que de creuser plus etroit d'emblee :
    /// l'entree du bas et la sortie du haut restent a pleine largeur, si bien que la
    /// transition entre la ligne droite et le puits se fait toute seule.
    /// </summary>
    private static bool NarrowClimbs(Plan plan)
    {
      if (plan.Thickness <= CLIMB_WIDTH)
      {
        return false;
      }

      // Du dessous du sol de la ligne du haut jusqu'au-dessus de la bouche du bas : le
      // puits ne mange donc ni l'une ni l'autre des lignes droites.
      int from = plan.TopFloorRow + 1;
      int to = plan.BottomFloorRow - CLIMB_MOUTH;

      if (to - from < 2)
      {
        return false;
      }

      for (int row = from; row <= to; row++)
      {
        for (int fill = 0; fill < plan.Thickness - CLIMB_WIDTH; fill++)
        {
          // Cote INTERIEUR : la paroi exterieure est celle du pourtour, on ne la touche
          // pas ; c'est le mur central qu'on avance vers elle.
          int leftCol = 1 + CLIMB_WIDTH + fill;
          int rightCol = plan.Columns - 2 - CLIMB_WIDTH - fill;

          if (leftCol >= 1 && leftCol <= plan.Columns - 2)
          {
            plan.Solids[row][leftCol] = true;
          }

          if (rightCol >= 1 && rightCol <= plan.Columns - 2)
          {
            plan.Solids[row][rightCol] = true;
          }
        }
      }

      return true;
    }

    /// <summary>Colonnes gardees libres de part et d'autre de la ligne de depart.</summary>
    private const int START_CLEAR = 14;

    /// <summary>
    /// Vide la zone de depart, et c'est la correction du defaut qui rendait les archers
    /// introuvables.
    ///
    /// <b>Un archer pose DANS la pierre ne se fait pas pousser a cote : il se fait
    /// teleporter en haut du niveau.</b> A la fin de <c>Player.Added</c>, le jeu appelle
    /// <c>SpawnedInsideSolidCheck</c>, qui cherche le premier solide touche et fait
    /// <c>Bottom = entity.Top</c>. Dans une salle ordinaire ce solide est un bloc, et
    /// l'archer remonte de quelques pixels. Ici c'est <c>LevelTiles</c>, une seule entite
    /// qui couvre le circuit ENTIER : son sommet est l'ordonnee zero, et l'archer se
    /// retrouve a -8, hors de l'ecran, immobile - depuis n'importe quel depart, ce qui
    /// est exactement ce que le releve montrait.
    ///
    /// Les obstacles commencaient une case apres la ligne de depart : la premiere forme
    /// tiree tombait donc regulierement sur le premier coureur. On degage la zone une
    /// fois tout pose, plutot que d'apprendre a chaque generateur ou ne pas ecrire -
    /// c'est une seule regle au lieu de quatre, et elle ne peut pas etre oubliee.
    /// </summary>
    private static void ClearStart(Plan plan)
    {
      int from = plan.FinishColumn - START_CLEAR;
      int to = plan.FinishColumn + 2;

      int floor = plan.StartOnTop ? plan.TopFloorRow : plan.BottomFloorRow;

      // Toute la hauteur du couloir de depart : un archer saute des la premiere image,
      // et un plafond a deux cases le renverrait dans le meme piege.
      int top = plan.StartOnTop ? 1 : floor - plan.Thickness;

      for (int row = top; row < floor; row++)
      {
        for (int col = from; col <= to; col++)
        {
          if (row >= 1 && row <= plan.Rows - 2 && col >= 1 && col <= plan.Columns - 2)
          {
            plan.Solids[row][col] = false;
          }
        }
      }

      // Les pieges aussi : de la boue ou une boule a pointes sur la ligne de depart
      // n'est pas un obstacle, c'est une sanction avant d'avoir joue.
      float left = (from - 1) * CELL;
      float right = (to + 2) * CELL;

      plan.Hazards.RemoveAll(h => h.X + Math.Max(h.Width, CELL) >= left && h.X <= right);
    }

    // ------------------------------------------------------------------
    // La geometrie
    // ------------------------------------------------------------------

    private static void CarveRing(Plan plan)
    {
      for (int row = 0; row < plan.Rows; row++)
      {
        for (int col = 0; col < plan.Columns; col++)
        {
          if (plan.InLane(row, col))
          {
            plan.Solids[row][col] = false;
          }
        }
      }
    }

    /// <summary>
    /// Pose des ilots dans les lignes droites : ce sont eux, les "plusieurs passages".
    ///
    /// Un ilot flottant coupe le couloir en deux : on passe dessous en courant, ou
    /// dessus en sautant - et le dessus est plus court quand il enchaine, plus long
    /// quand il se termine en cul-de-sac. C'est la seule facon de doubler quelqu'un qui
    /// occupe deja le sol, et cela suffit a rendre la trajectoire interessante sans
    /// qu'aucun chemin ne soit marque comme le bon.
    ///
    /// <b>Rien ne barre jamais toute la hauteur.</b> Un couloir bouche n'est pas un
    /// obstacle, c'est une panne : la course s'arrete et personne ne gagne.
    /// </summary>
    private static void Routes(Plan plan, int density)
    {
      int step = Math.Max(8, 26 - density * 2);

      // --- Ligne droite du bas ---
      BuildRun(plan, density, step,
          plan.Rows - 1 - plan.Thickness, plan.Rows - 2,
          plan.Thickness + 2, plan.Columns - plan.Thickness - 3);

      // --- Ligne droite du haut ---
      BuildRun(plan, density, step,
          1, plan.Thickness,
          plan.Thickness + 2, plan.Columns - plan.Thickness - 3);
    }

    /// <summary>Ilots et marches d'une ligne droite horizontale.</summary>
    private static void BuildRun(Plan plan, int density, int step,
        int topRow, int bottomRow, int fromCol, int toCol)
    {
      int col = fromCol + step;

      while (col < toCol - 6)
      {
        int width = Calc.Random.Range(4, 10);

        if (col + width >= toCol)
        {
          break;
        }

        switch (Calc.Random.Next(4))
        {
          case 0:
            // Un ilot a mi-hauteur : dessous ou dessus, au choix.
            Slab(plan, topRow + (bottomRow - topRow) / 2, col, width);
            break;

          case 1:
            // Une marche au sol, HAUTE D'UNE SEULE CASE.
            //
            // **Un archer saute dix-sept pixels, pas davantage.** Deux cases font vingt :
            // la marche cesse d'etre un obstacle et devient un mur, qu'on ne franchit
            // plus qu'au saut mural - or un bloc d'une colonne ne se remonte pas. Le
            // coureur s'arretait la, ce qui se voit tout de suite quand on joue et pas
            // du tout quand on relit le code.
            //
            // La seconde rangee ne revient qu'une fois sur cinq, et seulement en RETRAIT
            // d'une colonne de chaque cote : l'archer prend alors la premiere marche en
            // courant et la seconde depuis celle-ci.
            Slab(plan, bottomRow, col, width);

            if (width >= 4 && Calc.Random.Next(5) == 0)
            {
              Slab(plan, bottomRow - 1, col + 1, width - 2);
            }
            break;

          case 2:
            // Une PENTE : elle monte puis redescend, une case a la fois.
            width = Ramp(plan, bottomRow, col, toCol);
            break;

          default:
            // Une avancee depuis le plafond : elle force au sol, donc dans la boue et
            // les braises qu'on y a posees. Elle descend d'une case, deux au plus, et
            // jamais assez bas pour fermer le couloir - un archer debout mesure deux
            // cases, il doit toujours pouvoir passer dessous en courant.
            Slab(plan, topRow, col, width);

            if (bottomRow - topRow >= 5)
            {
              Slab(plan, topRow + 1, col + 1, Math.Max(1, width - 2));
            }
            break;
        }

        col += width + step;
      }
    }

    /// <summary>
    /// Une pente : elle monte, tient un palier, puis redescend.
    ///
    /// <b>Le jeu n'a pas de pentes</b> - son decor est une grille de cases pleines ou
    /// vides, et il n'existe aucune tuile inclinee. Ce qu'on peut lui demander de mieux
    /// est un escalier d'une case par colonne : c'est ce que fait cette forme, et le
    /// choix de tuile du jeu, qui regarde les voisines, en dessine les diagonales
    /// lui-meme. Un archer lance la monte sans sauter, ce qui est exactement ce qu'une
    /// pente doit donner.
    ///
    /// La descente est aussi longue que la montee : une pente qui s'arrete net redevient
    /// une falaise, et l'on retombe au lieu de repartir avec son elan.
    /// </summary>
    private static int Ramp(Plan plan, int floorRow, int col, int limit)
    {
      int rise = Calc.Random.Range(2, 5);
      int flat = Calc.Random.Range(1, 5);
      int width = rise * 2 + flat;

      if (col + width >= limit)
      {
        return 0;
      }

      for (int i = 0; i < width; i++)
      {
        // Hauteur de la colonne : on monte case par case, on tient, on redescend.
        int height = i < rise ? i + 1
                   : (i < rise + flat ? rise : width - i);

        for (int step = 0; step < height; step++)
        {
          Slab(plan, floorRow - step, col + i, 1);
        }
      }

      return width;
    }

    /// <summary>Une dalle pleine d'une rangee, bornee a la grille.</summary>
    private static void Slab(Plan plan, int row, int col, int width)
    {
      if (row < 1 || row > plan.Rows - 2)
      {
        return;
      }

      for (int x = col; x < col + width; x++)
      {
        if (x >= 1 && x <= plan.Columns - 2)
        {
          plan.Solids[row][x] = true;
        }
      }
    }

    /// <summary>
    /// Des prises dans les montants verticaux.
    ///
    /// <b>Sans elles, le circuit ne se boucle qu'au grappin</b>, et un joueur qui rate
    /// son lancer reste au fond. Les prises sont donc l'escalier de secours : lent, sur,
    /// toujours la. Le grappin reste la ligne rapide - c'est le rapport entre les deux
    /// qui fait l'interet du montant, pas l'un ou l'autre.
    ///
    /// Elles alternent d'un cote a l'autre : on monte en zigzag, ce qui laisse la
    /// diagonale libre pour le grappin.
    /// </summary>
    private static void Ladders(Plan plan)
    {
      int top = plan.Thickness + 2;
      int bottom = plan.Rows - plan.Thickness - 3;

      // Trois rangees d'ecart : c'est au-dessus d'un saut simple sur le papier, et
      // atteignable en pratique parce que la prise suivante est decalee, donc abordee
      // en course et non a l'arret.
      const int Rise = 3;

      int width = Math.Max(3, plan.Thickness / 3);
      bool left = true;

      for (int row = bottom; row > top; row -= Rise)
      {
        // Montant de gauche.
        int startL = left ? 1 : 1 + plan.Thickness - width;
        Slab(plan, row, startL, width);

        // Montant de droite, decale en sens inverse : les deux montants ne se montent
        // pas de la meme facon, et l'on ne fait pas deux fois le meme geste par tour.
        int startR = left ? plan.Columns - 1 - width : plan.Columns - 1 - plan.Thickness;
        Slab(plan, row, startR, width);

        left = !left;
      }
    }

    // ------------------------------------------------------------------
    // Les pieges
    // ------------------------------------------------------------------

    /// <summary>
    /// Boue, braises et boules a pointes, dans les lignes droites.
    ///
    /// <b>Ils genent, ils ne tuent pas</b> - sauf la boule, qui est le seul vrai danger
    /// et reste donc rare. C'est ce que demande une course : perdre du temps est une
    /// punition qui se rattrape, mourir n'en est pas une, c'est la fin de la partie pour
    /// celui qui la subit pendant que les autres continuent.
    ///
    /// Ils sont poses au SOL des lignes droites, la ou l'on court : les mettre dans les
    /// montants reviendrait a punir la montee, qui est deja la partie difficile.
    /// </summary>
    private static void Hazards(Plan plan, int density)
    {
      if (density <= 0)
      {
        return;
      }

      int step = Math.Max(10, 34 - density * 3);

      Strips(plan, step, plan.BottomFloorRow, plan.Thickness + 3, plan.Columns - plan.Thickness - 4);
      Strips(plan, step, plan.TopFloorRow, plan.Thickness + 3, plan.Columns - plan.Thickness - 4);

      Balls(plan, density);
    }

    /// <summary>Bandes de boue et de braises posees sur un sol.</summary>
    private static void Strips(Plan plan, int step, int floorRow, int fromCol, int toCol)
    {
      int col = fromCol + step / 2;

      while (col < toCol - 4)
      {
        int width = Calc.Random.Range(3, 7);

        if (col + width >= toCol)
        {
          break;
        }

        // La bande doit reposer sur du plein sur toute sa longueur, sinon elle flotte
        // au-dessus d'un ilot ou d'un trou et ne se comprend plus.
        if (Grounded(plan, floorRow, col, width))
        {
          plan.Hazards.Add(new Hazard
          {
            // Deux tiers de boue, un tiers de braises : la boue ralentit et se traverse,
            // les braises font perdre le controle. La seconde est plus punitive, elle
            // est donc plus rare.
            Kind = Calc.Random.Next(3) == 0 ? HazardKind.Coals : HazardKind.Mud,

            // Posee SUR le sol : la case au-dessus de la premiere case pleine.
            X = col * CELL,
            Y = (floorRow - 1) * CELL + CELL,
            Width = width * CELL,
          });
        }

        col += width + step;
      }
    }

    /// <summary>Le sol est-il plein, et le dessus libre, sur toute la bande ?</summary>
    private static bool Grounded(Plan plan, int floorRow, int col, int width)
    {
      for (int x = col; x < col + width; x++)
      {
        if (x < 1 || x > plan.Columns - 2)
        {
          return false;
        }

        if (!plan.Solids[floorRow][x] || plan.Solids[floorRow - 1][x])
        {
          return false;
        }
      }

      return true;
    }

    /// <summary>
    /// Les boules a pointes, suspendues au plafond des lignes droites.
    ///
    /// Le point d'accroche est dans la pierre et la boule pend en dessous : c'est ainsi
    /// que le jeu les declare, et le balancement vient de lui. On en pose peu - une
    /// poignee sur tout le circuit - parce qu'elles sont le seul element qui puisse
    /// arreter une course.
    /// </summary>
    private static void Balls(Plan plan, int density)
    {
      int count = density / 3;

      if (count <= 0)
      {
        return;
      }

      int from = plan.Thickness + 6;
      int to = plan.Columns - plan.Thickness - 7;

      if (to <= from)
      {
        return;
      }

      for (int i = 0; i < count * 2; i++)
      {
        bool bottomRun = i % 2 == 0;

        int col = Calc.Random.Range(from, to);

        int pivotRow = bottomRun ? plan.Rows - 1 - plan.Thickness : 1;
        int hangRow = pivotRow + Math.Max(3, plan.Thickness / 2);

        plan.Hazards.Add(new Hazard
        {
          Kind = HazardKind.Ball,
          X = col * CELL + CELL / 2,
          Y = hangRow * CELL,
          PivotX = col * CELL + CELL / 2,
          PivotY = pivotRow * CELL,
        });
      }
    }

    // ------------------------------------------------------------------
    // Grilles
    // ------------------------------------------------------------------

    private static bool[][] NewGrid(int rows, int columns)
    {
      var grid = new bool[rows][];

      for (int row = 0; row < rows; row++)
      {
        grid[row] = new bool[columns];
      }

      return grid;
    }

    private static void Fill(bool[][] grid, bool value)
    {
      for (int row = 0; row < grid.Length; row++)
      {
        for (int col = 0; col < grid[row].Length; col++)
        {
          grid[row][col] = value;
        }
      }
    }

    /// <summary>
    /// La chaine de bits que le chargeur attend.
    ///
    /// <b>Un retour de ligne par rangee, sans exception.</b> Calc.GetBitData ne change de
    /// rangee que sur un '\n' : sans eux, tout le niveau tient sur la premiere ligne et
    /// la lecture deborde de la grille. C'est le premier piege de tout niveau engendre,
    /// et il ne se voit qu'a l'execution.
    /// </summary>
    public static string Bits(bool[][] grid)
    {
      var text = new StringBuilder();

      for (int row = 0; row < grid.Length; row++)
      {
        for (int col = 0; col < grid[row].Length; col++)
        {
          text.Append(grid[row][col] ? '1' : '0');
        }

        text.Append('\n');
      }

      return text.ToString();
    }

    /// <summary>Une grille de bits vide aux memes dimensions, pour le fond.</summary>
    public static string EmptyBits(Plan plan)
    {
      return Bits(NewGrid(plan.Rows, plan.Columns));
    }
  }
}
