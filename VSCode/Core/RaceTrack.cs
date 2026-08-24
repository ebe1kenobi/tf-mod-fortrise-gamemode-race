using System;
using System.Text;
using Monocle;

namespace TFModFortRiseRace
{
  /// <summary>
  /// La piste : des couloirs paralleles, un par archer, et les memes obstacles dans
  /// chacun.
  ///
  /// **Les couloirs sont IDENTIQUES, et c'est ce qui fait la course.** Un terrain tire
  /// au hasard par couloir donnerait a l'un un mur de trois cases la ou l'autre a du
  /// plat : le vainqueur serait celui qui a eu de la chance, et personne ne pourrait
  /// dire qu'il a mieux joue. Le trace est donc calcule UNE fois, puis recopie.
  ///
  /// **Ils sont separes par de la pierre pleine.** Deux couloirs qui communiquent, ce
  /// n'est plus une course mais un versus etale en longueur - et surtout, un archer
  /// tombe chez le voisin ne saurait plus quelle ligne il court.
  ///
  /// **La hauteur d'un couloir depend du nombre de coureurs.** L'ecran fait toujours
  /// 240 pixels ; a huit, des couloirs confortables demanderaient un dezoom ou l'archer
  /// ne serait plus qu'une tache. On rend donc les couloirs plus bas quand ils sont
  /// nombreux, ce qui garde les archers lisibles au prix d'un plafond plus proche - un
  /// changement de jeu, mais un jeu qu'on voit.
  /// </summary>
  public static class RaceTrack
  {
    /// <summary>Cote d'une case, en pixels. C'est la grille du jeu.</summary>
    public const int CELL = 10;

    /// <summary>Colonnes d'un "ecran" de longueur. C'est l'unite du reglage.</summary>
    public const int SCREEN_COLS = 32;

    /// <summary>Colonnes de plat au depart, avant le premier obstacle.</summary>
    private const int START_RUN = 5;

    /// <summary>Colonnes de plat a l'arrivee, apres le dernier obstacle.</summary>
    private const int FINISH_RUN = 9;

    /// <summary>Le trace d'une course, tel que le niveau et la manche le lisent.</summary>
    public class Plan
    {
      /// <summary>Couloirs, donc coureurs.</summary>
      public int Lanes;

      public int Columns;
      public int Rows;

      /// <summary>Rangees jouables d'un couloir, plafond et sol exclus.</summary>
      public int Interior;

      /// <summary>Cases pleines. Indexation [rangee][colonne].</summary>
      public bool[][] Solids;

      /// <summary>Colonne de la ligne d'arrivee.</summary>
      public int FinishColumn;

      public int WidthPixels => Columns * CELL;
      public int HeightPixels => Rows * CELL;

      /// <summary>Rangee du SOL d'un couloir (la premiere rangee pleine sous lui).</summary>
      public int FloorRow(int lane)
      {
        return 1 + (lane + 1) * (Interior + 1) - 1;
      }

      /// <summary>Premiere rangee jouable d'un couloir, celle sous le plafond.</summary>
      public int CeilingRow(int lane)
      {
        return FloorRow(lane) - Interior;
      }

      /// <summary>Le haut de la case ou l'archer se pose au depart, en pixels.</summary>
      public float SpawnY(int lane)
      {
        return (FloorRow(lane) - 1) * CELL;
      }

      public float SpawnX()
      {
        return (START_RUN - 2) * CELL + CELL / 2f;
      }
    }

    /// <summary>
    /// Rangees jouables d'un couloir selon le nombre de coureurs.
    ///
    /// A deux, on peut s'offrir dix rangees : c'est presque une salle du jeu, et les
    /// sauts y sont ceux qu'on connait. Au-dela, chaque coureur ajoute sa bande a la
    /// hauteur totale, et la hauteur totale est ce qu'il faut faire tenir dans 240
    /// pixels. Cinq rangees - cinquante pixels - restent au-dessus de la hauteur d'un
    /// saut simple, donc le couloir se franchit toujours ; il ne pardonne juste plus
    /// les sauts inutiles.
    /// </summary>
    private static int InteriorFor(int lanes)
    {
      if (lanes <= 2)
      {
        return 10;
      }

      if (lanes == 3)
      {
        return 8;
      }

      if (lanes == 4)
      {
        return 6;
      }

      return 5;
    }

    public static Plan Build(int lanes, int lengthScreens, int density, bool identical)
    {
      lanes = Math.Max(1, Math.Min(8, lanes));
      lengthScreens = Math.Max(2, Math.Min(20, lengthScreens));

      int interior = InteriorFor(lanes);

      var plan = new Plan
      {
        Lanes = lanes,
        Interior = interior,
        Columns = lengthScreens * SCREEN_COLS,
        // Un plafond en haut, puis pour chaque couloir ses rangees jouables et la
        // pierre qui le separe du suivant. La derniere separation est le sol du niveau.
        Rows = 1 + lanes * (interior + 1)
      };

      plan.FinishColumn = plan.Columns - FINISH_RUN;

      plan.Solids = NewGrid(plan.Rows, plan.Columns);

      // Le cadre : tout est plein, puis on creuse les couloirs. Partir du plein plutot
      // que du vide garantit qu'aucune rangee de separation ne sera oubliee, et qu'un
      // archer ne peut pas sortir de la piste par un bord qu'on aurait manque.
      Fill(plan.Solids, true);

      bool[][] pattern = Pattern(plan, density);

      for (int lane = 0; lane < lanes; lane++)
      {
        bool[][] source = identical ? pattern : Pattern(plan, density);
        Carve(plan, lane, source);
      }

      return plan;
    }

    /// <summary>
    /// Creuse un couloir et y pose les obstacles du trace.
    ///
    /// Le trace est donne en coordonnees LOCALES au couloir (rangee 0 = juste sous le
    /// plafond) : c'est ce qui permet de le calculer une fois pour des couloirs qui ne
    /// sont pas a la meme hauteur.
    /// </summary>
    private static void Carve(Plan plan, int lane, bool[][] pattern)
    {
      int top = plan.CeilingRow(lane);

      for (int row = 0; row < plan.Interior; row++)
      {
        for (int col = 1; col < plan.Columns - 1; col++)
        {
          plan.Solids[top + row][col] = pattern[row][col];
        }
      }
    }

    /// <summary>
    /// Le trace d'un couloir : du plat, puis un obstacle, puis du plat.
    ///
    /// **Aucun trou dans le sol.** Le sol d'un couloir est le plafond du suivant : le
    /// percer ferait tomber un coureur chez son voisin. Tous les obstacles sont donc
    /// des choses a franchir - de la pierre qui monte, de la pierre qui descend, un mur
    /// perce - et jamais du vide.
    ///
    /// **Ils laissent toujours un passage.** Chaque forme est construite pour qu'il
    /// reste au moins deux rangees libres quelque part dans la colonne : une course
    /// dont un couloir se bouche n'a pas de vainqueur, elle a une panne.
    /// </summary>
    private static bool[][] Pattern(Plan plan, int density)
    {
      bool[][] cells = NewGrid(plan.Interior, plan.Columns);

      // Ecart entre deux obstacles. Une densite haute rapproche les obstacles ; on
      // garde un plancher de deux colonnes pour ne jamais coller deux formes l'une
      // contre l'autre, ce qui les rendrait infranchissables ensemble.
      int gapMin = Math.Max(2, 12 - density);
      int gapMax = gapMin + 6;

      int x = START_RUN;

      while (x < plan.FinishColumn - 4)
      {
        x += Calc.Random.Range(gapMin, gapMax + 1);

        if (x >= plan.FinishColumn - 4)
        {
          break;
        }

        x += Obstacle(cells, plan.Interior, x, plan.FinishColumn - 4);
      }

      return cells;
    }

    /// <summary>Pose une forme et rend le nombre de colonnes qu'elle occupe.</summary>
    private static int Obstacle(bool[][] cells, int interior, int x, int limit)
    {
      switch (Calc.Random.Next(4))
      {
        case 0:
          return Block(cells, interior, x, limit);
        case 1:
          return Overhang(cells, interior, x, limit);
        case 2:
          return Gate(cells, interior, x, limit);
        default:
          return Stairs(cells, interior, x, limit);
      }
    }

    /// <summary>
    /// Un bloc pose au sol : on saute par-dessus.
    ///
    /// **Il fait presque toujours une seule case.** Un archer de TowerFall saute dix-sept
    /// pixels, pas davantage : des deux cases, il ne monte plus qu'en se servant du mur,
    /// ce qui coute une seconde a chaque fois. Une piste faite de marches de deux cases
    /// ne se courrait pas, elle s'escaladerait. Les blocs hauts restent donc rares, et
    /// c'est ce qui leur donne leur poids quand ils arrivent.
    /// </summary>
    private static int Block(bool[][] cells, int interior, int x, int limit)
    {
      int width = Calc.Random.Range(1, 3);
      int height = Calc.Random.Next(5) == 0 ? Calc.Random.Range(2, 4) : 1;

      height = Math.Min(height, Math.Max(1, interior - 2));

      for (int col = x; col < x + width && col < limit; col++)
      {
        for (int row = interior - height; row < interior; row++)
        {
          cells[row][col] = true;
        }
      }

      return width;
    }

    /// <summary>
    /// De la pierre qui pend du plafond : on passe dessous, donc on ne saute pas.
    ///
    /// Elle laisse deux rangees libres au sol. C'est la hauteur d'un archer debout, et
    /// c'est volontaire : le passage est possible en courant, et seulement en courant.
    /// </summary>
    private static int Overhang(bool[][] cells, int interior, int x, int limit)
    {
      int width = Calc.Random.Range(2, 5);
      int height = Math.Max(1, interior - 2);

      for (int col = x; col < x + width && col < limit; col++)
      {
        for (int row = 0; row < height; row++)
        {
          cells[row][col] = true;
        }
      }

      return width;
    }

    /// <summary>
    /// Un mur perce d'une ouverture de deux rangees : il faut viser son saut.
    ///
    /// **L'ouverture est posee juste au-dessus d'une marche basse, jamais en hauteur.**
    /// Une ouverture au milieu du mur serait belle a regarder et infranchissable a
    /// jouer : la marche sous elle ferait quatre cases, et l'on ne monte quatre cases
    /// qu'au saut de mur - or un mur d'une seule colonne ne se remonte pas. La forme
    /// suit donc ce que l'archer sait faire, et pas l'inverse.
    /// </summary>
    private static int Gate(bool[][] cells, int interior, int x, int limit)
    {
      int width = Calc.Random.Range(1, 3);
      int step = Math.Min(Calc.Random.Next(3) == 0 ? 2 : 1, Math.Max(1, interior - 3));

      for (int col = x; col < x + width && col < limit; col++)
      {
        for (int row = 0; row < interior; row++)
        {
          // Plein partout sauf les deux rangees juste au-dessus de la marche.
          cells[row][col] = row < interior - step - 2 || row >= interior - step;
        }
      }

      return width;
    }

    /// <summary>Un escalier qui monte : trois marches, trois appuis.</summary>
    private static int Stairs(bool[][] cells, int interior, int x, int limit)
    {
      int steps = Calc.Random.Range(2, 4);

      for (int i = 0; i < steps; i++)
      {
        int col = x + i;

        if (col >= limit)
        {
          break;
        }

        for (int row = interior - 1 - i; row < interior; row++)
        {
          if (row >= 0)
          {
            cells[row][col] = true;
          }
        }
      }

      return steps;
    }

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
    /// **Un retour de ligne par rangee, sans exception.** Calc.GetBitData ne change de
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
