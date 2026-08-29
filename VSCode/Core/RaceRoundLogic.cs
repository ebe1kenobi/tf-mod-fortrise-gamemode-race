using System;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseRace
{
  /// <summary>
  /// La manche : tout le monde sur le MEME circuit, et le premier a boucler ses tours
  /// prend la manche.
  ///
  /// <b>Elle ne descend pas du dernier survivant.</b> Il n'y a rien a survivre :
  /// personne ne peut tuer personne (voir RacePlayerPatches). La manche se termine
  /// quand la ligne est franchie pour la derniere fois, pas quand il ne reste qu'un
  /// archer.
  ///
  /// <b>Elle conduit la camera.</b> Un circuit de mille pixels de large ne tient pas
  /// dans un ecran, et personne d'autre dans le jeu ne sait ou regarder. Deux facons de
  /// le faire, et elles donnent deux jeux differents : cadrer TOUT LE MONDE garde le
  /// groupe ensemble au prix d'un dezoom qui rapetisse les archers ; suivre LE MENEUR
  /// garde des archers lisibles au prix de laisser les autres hors champ - ils ne
  /// meurent pas pour autant, ils courent en aveugle.
  /// </summary>
  public class RaceRoundLogic : RoundLogic
  {
    /// <summary>Zoom plancher : en dessous, un archer n'est plus qu'un point.</summary>
    private const float MIN_ZOOM = 0.3f;

    /// <summary>Marge autour du groupe quand la camera le cadre entier.</summary>
    private const float GROUP_MARGIN = 40f;

    /// <summary>Pixels par image, au plus, pour la camera.</summary>
    private const float CAM_SPEED = 12f;

    /// <summary>Vitesse de variation du zoom, par image.</summary>
    private const float ZOOM_SPEED = 0.012f;

    /// <summary>Images laissees aux autres apres la premiere arrivee.</summary>
    private const float GRACE = 900f;

    /// <summary>Images d'attente sur le classement avant de rendre la main.</summary>
    private const float EPILOGUE = 200f;

    /// <summary>Duree maximale d'une course, en images. Filet de securite.</summary>
    private const float LIMIT = 60f * 60f * 6f;

    /// <summary>
    /// Images pendant lesquelles on verifie que les coureurs sont restes ou on les a
    /// poses.
    ///
    /// Une demi-seconde : le decompte d'avant-manche dure bien plus, donc la correction
    /// a lieu pendant que tout le monde attend le depart, et personne ne la voit.
    /// </summary>
    private const float SETTLE_FRAMES = 30f;

    private RaceTrack.Plan plan;
    private RaceFinishLine line;

    private bool[] racing;
    private int[] laps;
    private bool[] armed;
    private int[] rank;
    private float[] finished;
    private bool[] gone;

    /// <summary>Ou chaque coureur a ete pose. Sert a verifier qu'il y est reste.</summary>
    private Vector2[] placed;

    /// <summary>Images restantes pendant lesquelles on verifie le placement.</summary>
    private float settle;

    private float clock;
    private float sinceFirst;
    private float epilogue;
    private int crossed;
    private bool over;
    private bool ended;

    private float camX;
    private float camY;
    private float zoom = 1f;

    /// <summary>Images ecoulees depuis le dernier releve de diagnostic.</summary>
    private float probe;

    /// <summary>Releves deja ecrits. On s'arrete a cinq : c'est un releve, pas un journal.</summary>
    private int probes;

    /// <summary>Sans miasma : la course a sa propre horloge, rien ne doit la presser.</summary>
    public RaceRoundLogic(Session session) : base(session, false)
    {
    }

    /// <summary>Secondes depuis le depart. Lue par l'affichage.</summary>
    public float Seconds => clock / 60f;

    /// <summary>Vrai une fois la course close.</summary>
    public bool Over => over;

    /// <summary>Tours a boucler pour gagner.</summary>
    public int Target => Math.Max(1, TFModFortRiseRaceModule.Settings.RaceLaps);

    public bool Racing(int playerIndex)
    {
      return racing != null && playerIndex < racing.Length && racing[playerIndex];
    }

    /// <summary>Tours deja boucles.</summary>
    public int Laps(int playerIndex)
    {
      return laps != null && playerIndex < laps.Length ? laps[playerIndex] : 0;
    }

    /// <summary>Rang d'arrivee, ou zero si l'archer court encore.</summary>
    public int Rank(int playerIndex)
    {
      return rank != null && playerIndex < rank.Length ? rank[playerIndex] : 0;
    }

    /// <summary>Temps d'arrivee en secondes, ou zero.</summary>
    public float TimeOf(int playerIndex)
    {
      return finished != null && playerIndex < finished.Length ? finished[playerIndex] / 60f : 0f;
    }

    /// <summary>Vrai pour un archer tombe avant la fin.</summary>
    public bool Gone(int playerIndex)
    {
      return gone != null && playerIndex < gone.Length && gone[playerIndex];
    }

    /// <summary>
    /// Avancement total, en tours : la part de course faite.
    ///
    /// Le tour entamé compte pour ce qu'il vaut, et sa mesure est l'ANGLE autour du
    /// centre du circuit. C'est la seule grandeur qui croisse regulierement sur un
    /// anneau - une abscisse repartirait a zero a chaque virage, et la distance au
    /// centre ne dirait rien du tout.
    /// </summary>
    public float Progress(int playerIndex)
    {
      if (plan == null || !Racing(playerIndex))
      {
        return 0f;
      }

      if (Rank(playerIndex) > 0)
      {
        return Target;
      }

      Player player = Find(playerIndex);

      if (player == null)
      {
        return laps[playerIndex];
      }

      return laps[playerIndex] + Angle(player.Position);
    }

    /// <summary>
    /// Position sur le tour, de zero a un, comptee depuis la ligne.
    ///
    /// L'angle est pris autour du centre du circuit et remis a l'endroit de la ligne :
    /// un archer qui vient de franchir la ligne est a zero, un archer sur le point de la
    /// refranchir est proche de un.
    /// </summary>
    private float Angle(Vector2 at)
    {
      float cx = plan.WidthPixels / 2f;
      float cy = plan.HeightPixels / 2f;

      double here = Math.Atan2(at.Y - cy, at.X - cx);
      double start = Math.Atan2(plan.BottomLaneMiddle - cy,
          plan.FinishColumn * RaceTrack.CELL - cx);

      // Le sens de la course - vers la droite en bas de l'ecran - est celui des angles
      // DECROISSANTS, l'ordonnee du jeu allant vers le bas. D'ou la soustraction dans
      // cet ordre.
      double turned = start - here;

      while (turned < 0d) { turned += Math.PI * 2d; }
      while (turned >= Math.PI * 2d) { turned -= Math.PI * 2d; }

      return (float)(turned / (Math.PI * 2d));
    }

    public override void OnLevelLoadFinish()
    {
      base.OnLevelLoadFinish();

      try
      {
        Setup();
      }
      catch (Exception e)
      {
        Logger.Error("RaceRoundLogic.OnLevelLoadFinish: " + e);
      }
    }

    private void Setup()
    {
      plan = RaceLevelSystem.Current;

      int slots = TFGame.Players.Length;

      racing = new bool[slots];
      laps = new int[slots];
      armed = new bool[slots];
      rank = new int[slots];
      finished = new float[slots];
      gone = new bool[slots];
      placed = new Vector2[slots];
      settle = SETTLE_FRAMES;

      clock = 0f;
      sinceFirst = 0f;
      epilogue = EPILOGUE;
      crossed = 0;
      over = false;
      ended = false;

      // Monocle n'appelle ni Removed ni ne vide Scene en fin de manche : le registre
      // des grappins doit etre vide ICI, au debut, et pas seulement a la fin.
      RaceGrapple.Reset();
      RaceWrapPatches.Reset();
      RacePlayerPatches.Reset();

      Level level = Session.CurrentLevel;

      level.Add(new VersusStart(Session));

      if (plan == null)
      {
        // Le niveau engendre a echoue et l'on joue sur une salle ordinaire : on se
        // rabat sur l'apparition du jeu, faute de circuit ou placer qui que ce soit.
        Players = SpawnPlayersFFA();
        return;
      }

      Players = SpawnRacers(level);

      // **La camera part DEJA sur la ligne de depart, a zoom plein.**
      //
      // Elle partait du coin haut-gauche au zoom d'ensemble, et rejoignait les coureurs
      // en convergeant : une seconde entiere pendant laquelle la vue traversait le
      // circuit, et une fenetre ou les archers passaient sous le bas de l'ecran. Poser
      // la bonne vue tout de suite ne coute rien et supprime la traversee.
      Vector2 start = plan.StartAt(0, 1);

      zoom = 1f;
      camX = MathHelper.Clamp(start.X - WinW / 2f, 0f, Math.Max(0f, plan.WidthPixels - WinW));
      camY = MathHelper.Clamp(start.Y - WinH / 2f, 0f, Math.Max(0f, plan.HeightPixels - WinH));

      // **Un releve, pas une supposition.** Les archers ne s'affichent pas et trois
      // hypotheses successives sont tombees a cote : on ecrit donc ce qu'on POSE, puis
      // ce que le jeu en fait. Une ligne par manche, plus cinq releves espaces d'une
      // seconde : de quoi trancher entre "mal places", "mal cadres" et "mal dessines"
      // sans avoir a deviner une quatrieme fois.
      // **La GRILLE que le jeu a reellement batie**, et non celle qu'on lui a decrite.
      // Le trace dit que les archers sont poses a 709 puis se retrouvent a -8 avant la
      // premiere image, sans que le bouclage soit en cause. Il reste une possibilite
      // qu'on n'a jamais verifiee : que la grille de collision fasse encore 32x24 - la
      // taille codee en dur du jeu - auquel cas 709 est hors du monde, et tout ce qui
      // suit est une consequence.
      Monocle.Grid grid = level.Tiles?.Grid;

      string built = grid != null
          ? $"{grid.CellsX}x{grid.CellsY} cases de {grid.CellWidth:0}x{grid.CellHeight:0}"
          : "AUCUNE";

      bool solidAtStart = level.CollideCheck(start, GameTags.Solid);
      bool solidBelow = level.CollideCheck(start + Vector2.UnitY * 2f, GameTags.Solid);

      Logger.Info($"[Race] pose : circuit {plan.WidthPixels}x{plan.HeightPixels}px, "
          + $"couloir {plan.Thickness}, ligne col {plan.FinishColumn}, "
          + $"depart {start.X:0},{start.Y:0} | camera {camX:0},{camY:0} zoom {zoom:0.00} "
          + $"| ecran {WinW:0}x{WinH:0}");

      Logger.Info($"[Race] grille batie : {built} | depart dans le solide ? "
          + $"{(solidAtStart ? "OUI" : "non")} | sol dessous ? {(solidBelow ? "oui" : "NON")}"
          + $" | course active ? {(RaceRenderPatches.IsRaceActive() ? "oui" : "NON")}");

      probe = 0f;
      probes = 0;

      line = new RaceFinishLine(
          new Vector2(plan.FinishColumn * RaceTrack.CELL + RaceTrack.CELL / 2f,
              plan.BottomLaneMiddle),
          plan.LaneHeight);

      line.OnCross = Cross;
      level.Add(line);

      var check = new RaceCheckpoint(
          new Vector2(plan.CheckColumn * RaceTrack.CELL + RaceTrack.CELL / 2f,
              plan.TopLaneMiddle),
          plan.LaneHeight);

      check.OnPass = Pass;
      level.Add(check);

      level.Add(new RaceHud(this));
    }

    /// <summary>
    /// Tous les coureurs sur la ligne de depart, cote a cote.
    ///
    /// Ils ne sont plus separes : c'est tout le changement de ce mode. Se genant les uns
    /// les autres au depart fait partie de la course, exactement comme se doubler dans
    /// un virage.
    /// </summary>
    private int SpawnRacers(Level level)
    {
      int count = 0;
      int total = 0;

      for (int i = 0; i < TFGame.Players.Length; i++)
      {
        if (TFGame.Players[i])
        {
          total++;
        }
      }

      for (int i = 0; i < TFGame.Players.Length; i++)
      {
        if (!TFGame.Players[i])
        {
          continue;
        }

        racing[i] = true;

        Vector2 at = Free(level, plan.StartAt(count, total));
        placed[i] = at;

        var racer = new Player(i, at, Allegiance.Neutral, Allegiance.Neutral,
            Session.GetPlayerInventory(i), Session.GetSpawnHatState(i), true, true, true);

        level.Add(racer);

        // Ce que l'archer PORTE au sortir de son constructeur, avant que quoi que ce
        // soit d'autre y touche : c'est le premier des deux bouts entre lesquels il se
        // fait deplacer.
        Logger.Info($"[Race] P{i + 1} demande {at.X:0},{at.Y:0}"
            + $" -> construit {racer.X:0},{racer.Y:0}");

        count++;
      }

      return count;
    }

    /// <summary>
    /// Le premier endroit libre au-dessus du point vise.
    ///
    /// <b>Filet de securite, et il en faut un ici.</b> La zone de depart est degagee a
    /// la generation, mais si un jour elle ne l'etait pas, le prix ne serait pas une
    /// gene : le jeu appelle <c>SpawnedInsideSolidCheck</c> a la fin de
    /// <c>Player.Added</c> et fait <c>Bottom = solide.Top</c>. Le solide d'un circuit
    /// engendre est <c>LevelTiles</c>, une seule entite qui le couvre en entier - son
    /// sommet est l'ordonnee zero, et l'archer part a -8, hors de l'ecran, pour ne plus
    /// bouger. Une case de trop dans le mauvais coin rend la course injouable sans rien
    /// dire.
    ///
    /// On monte plutot qu'on ne descend : le sol est en dessous, la place est au-dessus.
    /// </summary>
    private static Vector2 Free(Level level, Vector2 wanted)
    {
      for (int step = 0; step < 12; step++)
      {
        var at = new Vector2(wanted.X, wanted.Y - step * RaceTrack.CELL);

        // On teste la BOITE et non un point : les pieds sont huit pixels sous la
        // position, la tete six au-dessus. Un point libre entre les deux ne dit rien de
        // ce que l'archer occupera vraiment - c'est ce qui laissait passer un depart les
        // pieds dans la pierre.
        if (!level.CollideCheck(at + Vector2.UnitY * RaceTrack.FEET, GameTags.Solid)
            && !level.CollideCheck(at, GameTags.Solid)
            && !level.CollideCheck(at - Vector2.UnitY * 6f, GameTags.Solid))
        {
          return at;
        }
      }

      return wanted;
    }

    public override void OnRoundStart()
    {
      base.OnRoundStart();

      line?.Open();
    }

    public override void OnUpdate()
    {
      base.OnUpdate();

      try
      {
        Advance();
      }
      catch (Exception e)
      {
        Logger.Error("RaceRoundLogic.OnUpdate: " + e);
      }
    }

    private void Advance()
    {
      Level level = Session?.CurrentLevel;

      if (level == null || plan == null)
      {
        return;
      }

      Settle(level);
      Camera(level);
      Probe(level);

      if (over)
      {
        Epilogue(level);
        return;
      }

      if (!RoundStarted)
      {
        return;
      }

      clock += Engine.TimeMult;

      if (crossed > 0)
      {
        sinceFirst += Engine.TimeMult;
      }

      Sweep(level);

      if (Left() == 0 || (crossed > 0 && sinceFirst >= GRACE) || clock >= LIMIT)
      {
        Close();
      }
    }

    /// <summary>
    /// Remet en piste les archers tombes.
    ///
    /// <b>Une chute ne sort pas de la course.</b> Personne ne peut tuer personne, donc
    /// mourir ne peut venir que d'un piege ou d'une maladresse - et perdre la partie pour
    /// une boule a pointes serait sans commune mesure. On repart de la ligne de depart,
    /// tours conserves : le prix est le temps perdu a revenir, ce qui est deja lourd sur
    /// un circuit.
    /// </summary>
    private void Sweep(Level level)
    {
      for (int i = 0; i < racing.Length; i++)
      {
        if (!racing[i] || rank[i] > 0)
        {
          continue;
        }

        Player player = Find(i);

        if (player != null && !player.Dead)
        {
          gone[i] = false;
          continue;
        }

        if (player != null)
        {
          // Il meurt en ce moment meme : on attend qu'il quitte la scene, sinon on
          // poserait un second archer du meme index a cote de son cadavre.
          continue;
        }

        gone[i] = true;

        try
        {
          level.Add(new Player(i, plan.StartAt(0, 1),
              Allegiance.Neutral, Allegiance.Neutral,
              Session.GetPlayerInventory(i), Session.GetSpawnHatState(i), false, false, true));

          // On revient AVANT la ligne : le poste de controle est desarme, donc ce
          // passage-la ne comptera pas de tour. Rentrer par la ligne ne doit pas
          // rapporter ce qu'on n'a pas couru.
          armed[i] = false;
        }
        catch (Exception e)
        {
          Logger.Error($"RaceRoundLogic.Sweep({i}): " + e.Message);
        }
      }
    }

    /// <summary>
    /// Cinq releves espaces d'une seconde : ou sont vraiment les archers, et ou
    /// regarde vraiment la camera.
    ///
    /// On releve la position que le JEU leur donne, pas celle qu'on leur a posee : entre
    /// les deux il y a le placement anti-ecrasement, la gravite, et tout ce qui peut
    /// deplacer un archer a son arrivee. C'est precisement cet ecart qu'on cherche.
    /// </summary>
    private void Probe(Level level)
    {
      if (probes >= 5)
      {
        return;
      }

      probe += Engine.TimeMult;

      // Le premier releve tout de suite, les suivants espaces : c'est entre l'ajout et
      // la premiere image que l'archer se fait deplacer, et une seconde d'attente
      // sautait par-dessus le moment qui nous interesse.
      if (probes > 0 && probe < 60f)
      {
        return;
      }

      probe = 0f;
      probes++;

      var seen = new System.Text.StringBuilder();
      int count = 0;

      foreach (Entity entity in level[GameTags.Player])
      {
        if (entity is Player player)
        {
          count++;

          // La vitesse et l'appui disent si l'archer TOMBE, s'il est POSE, ou s'il est
          // simplement tenu la par quelque chose. Trois causes tres differentes, que la
          // seule position ne distingue pas.
          seen.Append($" P{player.PlayerIndex + 1}={player.X:0},{player.Y:0}")
              .Append($"(vy={player.Speed.Y:0.0} sol={(player.OnGround ? "oui" : "non")}")
              .Append($" etat={player.State})");
        }
      }

      Logger.Info($"[Race] releve {probes} : camera {camX:0},{camY:0} zoom {zoom:0.00}"
          + $" | {count} archer(s)" + seen);
    }

    /// <summary>
    /// Remet sur la ligne un coureur qui n'y est pas reste.
    ///
    /// <b>Une garantie, pas une explication.</b> On sait qu'un archer pose sur la ligne
    /// se retrouve parfois en haut du circuit, hors de l'ecran et immobile ; on a coupe
    /// la seule cause identifiee - le replacement d'urgence du jeu, qui prend le sommet
    /// de LevelTiles pour le sommet d'un bloc. S'il en reste une autre, elle produira le
    /// meme symptome, et une course dont les coureurs sont invisibles est une course
    /// perdue.
    ///
    /// On verifie donc, pendant la demi-seconde du decompte, que chacun est reste ou on
    /// l'a mis. Et l'on ECRIT dans le journal quand il a fallu corriger : une garantie
    /// silencieuse cacherait le defaut au lieu de le montrer, ce qui a deja coute assez
    /// d'essais.
    /// </summary>
    private void Settle(Level level)
    {
      if (settle <= 0f || placed == null)
      {
        return;
      }

      settle -= Engine.TimeMult;

      for (int i = 0; i < racing.Length; i++)
      {
        if (!racing[i])
        {
          continue;
        }

        Player player = Find(i);

        if (player == null || player.Dead)
        {
          continue;
        }

        // Quarante pixels : de quoi laisser un archer glisser ou tomber d'une marche,
        // pas de quoi laisser passer une teleportation a l'autre bout du circuit.
        if (Math.Abs(player.Y - placed[i].Y) < 40f && Math.Abs(player.X - placed[i].X) < 40f)
        {
          continue;
        }

        Logger.Info($"[Race] P{i + 1} n'est pas reste sur la ligne :"
            + $" {player.X:0},{player.Y:0} au lieu de {placed[i].X:0},{placed[i].Y:0}"
            + " - remis en place");

        player.Position = placed[i];
        player.Speed = Vector2.Zero;
      }
    }

    /// <summary>Coureurs encore en piste.</summary>
    private int Left()
    {
      int count = 0;

      for (int i = 0; i < racing.Length; i++)
      {
        if (racing[i] && rank[i] == 0)
        {
          count++;
        }
      }

      return count;
    }

    /// <summary>Le poste de controle : il ARME le tour en cours.</summary>
    private void Pass(Player player)
    {
      int index = player.PlayerIndex;

      if (index >= 0 && index < armed.Length)
      {
        armed[index] = true;
      }
    }

    /// <summary>
    /// Un archer coupe la ligne dans le bon sens.
    ///
    /// Le tour ne compte que si le poste de controle a ete passe depuis le dernier
    /// franchissement : c'est ce qui distingue un tour d'un aller-retour sur place. Le
    /// premier passage, celui du depart, n'est donc jamais compte - les coureurs
    /// partent juste avant la ligne, poste desarme.
    /// </summary>
    private void Cross(Player player)
    {
      int index = player.PlayerIndex;

      if (index < 0 || index >= rank.Length || rank[index] > 0 || !armed[index])
      {
        return;
      }

      armed[index] = false;
      laps[index]++;

      if (laps[index] < Target)
      {
        Sounds.sfx_multiCoinEarned.Play(player.X, 1f);
        return;
      }

      crossed++;
      rank[index] = crossed;
      finished[index] = clock;

      Sounds.sfx_darkWorldGo.Play(player.X, 1f);

      // Il quitte la piste : le laisser sur place le ferait gener ceux qui bouclent
      // encore, et la camera devrait continuer a le compter alors qu'il n'a plus rien a
      // faire. Sa place au classement, elle, est acquise.
      player.RemoveSelf();
    }

    private Player Find(int playerIndex)
    {
      Level level = Session?.CurrentLevel;

      if (level == null)
      {
        return null;
      }

      foreach (Entity entity in level[GameTags.Player])
      {
        if (entity is Player player && player.PlayerIndex == playerIndex)
        {
          return player;
        }
      }

      return null;
    }

    private void Close()
    {
      if (over)
      {
        return;
      }

      over = true;
      epilogue = EPILOGUE;
    }

    /// <summary>
    /// Le point va au premier arrive, et a personne si personne n'arrive.
    /// </summary>
    private void Epilogue(Level level)
    {
      epilogue -= Engine.TimeMult;

      if (epilogue > 0f || ended)
      {
        return;
      }

      ended = true;

      for (int i = 0; i < rank.Length; i++)
      {
        if (rank[i] == 1)
        {
          AddScore(i, 1);
        }
      }

      InsertCrownEvent();

      level.Ending = true;
      Session.EndRound();
    }

    // ---- Camera -------------------------------------------------------------

    /// <summary>Largeur de la fenetre visible : 320, ou davantage avec WiderSet.</summary>
    private static float WinW
    {
      get
      {
        Monocle.Screen screen = Engine.Instance != null ? Engine.Instance.Screen : null;
        return screen != null ? screen.Width : 320f;
      }
    }

    private const float WinH = 240f;

    /// <summary>Le zoom qui ferait tenir le circuit entier dans l'ecran.</summary>
    private float FitZoom
    {
      get
      {
        float fit = Math.Min(WinW / Math.Max(1f, plan.WidthPixels),
                             WinH / Math.Max(1f, plan.HeightPixels));

        return MathHelper.Clamp(fit, MIN_ZOOM, 1f);
      }
    }

    /// <summary>
    /// Ou regarder, selon le reglage.
    ///
    /// <b>Suivre le meneur</b> : la camera se cale sur celui qui a le plus avance, a
    /// zoom plein. Les archers restent lisibles, les retardataires sortent du champ -
    /// ils ne meurent pas pour autant, mais ils courent sans se voir.
    ///
    /// <b>Cadrer tout le monde</b> : la camera prend la boite qui contient tous les
    /// coureurs et dezoome jusqu'a ce qu'elle y tienne. Personne n'est perdu de vue, au
    /// prix d'archers qui retrecissent quand le groupe s'etire.
    ///
    /// Sur un circuit, "cadrer tout le monde" a une limite qu'une ligne droite n'avait
    /// pas : deux coureurs a l'oppose de l'anneau ne se rapprochent JAMAIS. Le dezoom
    /// s'arrete alors sur le circuit entier, ce qui est exactement la bonne reponse -
    /// une vue de dessus ou l'on voit qui mene.
    /// </summary>
    private void Camera(Level level)
    {
      float targetZoom = zoom;
      float targetX = camX;
      float targetY = camY;

      bool follow = TFModFortRiseRaceModule.Settings.RaceFollowLeader;

      if (Box(out float minX, out float minY, out float maxX, out float maxY, follow))
      {
        if (follow)
        {
          targetZoom = 1f;
        }
        else
        {
          float spreadX = maxX - minX + 2f * GROUP_MARGIN;
          float spreadY = maxY - minY + 2f * GROUP_MARGIN;

          targetZoom = MathHelper.Clamp(
              Math.Min(WinW / Math.Max(1f, spreadX), WinH / Math.Max(1f, spreadY)),
              FitZoom, 1f);
        }

        float visibleX = WinW / targetZoom;
        float visibleY = WinH / targetZoom;

        targetX = (minX + maxX) / 2f - visibleX / 2f;
        targetY = (minY + maxY) / 2f - visibleY / 2f;
      }

      zoom = Calc.Approach(zoom, targetZoom, ZOOM_SPEED * Engine.TimeMult);

      float windowX = WinW / zoom;
      float windowY = WinH / zoom;

      targetX = MathHelper.Clamp(targetX, 0f, Math.Max(0f, plan.WidthPixels - windowX));
      targetY = MathHelper.Clamp(targetY, 0f, Math.Max(0f, plan.HeightPixels - windowY));

      camX = Calc.Approach(camX, targetX, CAM_SPEED * Engine.TimeMult);
      camY = Calc.Approach(camY, targetY, CAM_SPEED * Engine.TimeMult);

      level.Camera.Zoom = zoom;
      level.Camera.Position = new Vector2(camX, camY);

      // Le jeu dessine une barre noire de deux pixels quand la camera n'est pas a
      // l'origine, gardee par un test d'origine nulle. Une origine minuscule fait
      // echouer le test sans deplacer la vue : elle est castee en entier dans la
      // matrice de la camera.
      level.Camera.Origin = new Vector2(0.0001f, 0f);
    }

    /// <summary>
    /// La boite des coureurs a suivre : tous, ou le seul meneur.
    /// </summary>
    private bool Box(out float minX, out float minY, out float maxX, out float maxY,
        bool leaderOnly)
    {
      minX = float.MaxValue;
      minY = float.MaxValue;
      maxX = float.MinValue;
      maxY = float.MinValue;

      Player leader = null;
      float best = float.MinValue;

      for (int i = 0; i < racing.Length; i++)
      {
        if (!racing[i] || rank[i] > 0)
        {
          continue;
        }

        Player player = Find(i);

        if (player == null || player.Dead)
        {
          continue;
        }

        if (leaderOnly)
        {
          float progress = Progress(i);

          if (progress > best)
          {
            best = progress;
            leader = player;
          }

          continue;
        }

        minX = Math.Min(minX, player.X);
        maxX = Math.Max(maxX, player.X);
        minY = Math.Min(minY, player.Y);
        maxY = Math.Max(maxY, player.Y);
      }

      if (leaderOnly)
      {
        if (leader == null)
        {
          return false;
        }

        minX = maxX = leader.X;
        minY = maxY = leader.Y;
        return true;
      }

      return maxX > float.MinValue;
    }
  }
}
