using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseRace
{
  /// <summary>
  /// La manche : tout le monde part ensemble, chacun dans son couloir.
  ///
  /// **Elle ne descend pas du dernier survivant.** Il n'y a rien a survivre : les
  /// couloirs sont etanches, personne ne peut toucher personne. La manche se termine
  /// quand la ligne est franchie, pas quand il ne reste qu'un archer - et la logique du
  /// jeu, qui arrete tout des qu'il n'en reste qu'un, terminerait la course a la
  /// premiere arrivee alors que c'est justement la que se joue le classement.
  ///
  /// **Elle place elle-meme ses coureurs.** L'apparition du jeu melange les points au
  /// hasard ; ici la place n'est pas decorative, c'est le couloir - et deux archers dans
  /// le meme couloir, ou un couloir vide, ne seraient pas une course.
  ///
  /// **Elle conduit la camera.** Une piste de trois mille pixels ne tient pas dans un
  /// ecran, et personne d'autre dans le jeu ne sait ou regarder.
  /// </summary>
  public class RaceRoundLogic : RoundLogic
  {
    /// <summary>Zoom plancher : en dessous, un archer n'est plus qu'un point.</summary>
    private const float MIN_ZOOM = 0.35f;

    /// <summary>Marge gardee libre devant le meneur et derriere le dernier.</summary>
    private const float EDGE_MARGIN = 22f;

    /// <summary>Marge autour du groupe quand la camera le cadre entier.</summary>
    private const float GROUP_MARGIN = 28f;

    /// <summary>Pixels par image, au plus, pour la camera.</summary>
    private const float CAM_SPEED = 9f;

    /// <summary>Vitesse de variation du zoom, par image.</summary>
    private const float ZOOM_SPEED = 0.012f;

    /// <summary>Retard du mur derriere le bord gauche visible, en pixels.</summary>
    private const float WALL_LAG = 4f;

    /// <summary>Images laissees aux autres apres la premiere arrivee.</summary>
    private const float GRACE = 900f;

    /// <summary>Images d'attente sur le classement avant de rendre la main.</summary>
    private const float EPILOGUE = 200f;

    /// <summary>Duree maximale d'une course, en images. Filet de securite.</summary>
    private const float LIMIT = 60f * 60f * 4f;

    private readonly List<RaceGoal> goals = new List<RaceGoal>();

    private RaceTrack.Plan plan;
    private RaceWall wall;

    private int[] lane;
    private int[] rank;
    private float[] finished;
    private bool[] gone;

    private float clock;
    private float sinceFirst;
    private float epilogue;
    private int crossed;
    private bool over;
    private bool ended;

    private float camX;
    private float camY;
    private float zoom = 1f;

    /// <summary>Sans miasma : la course a sa propre horloge, rien ne doit la presser.</summary>
    public RaceRoundLogic(Session session) : base(session, false)
    {
    }

    /// <summary>Secondes depuis le depart. Lue par l'affichage.</summary>
    public float Seconds => clock / 60f;

    /// <summary>Vrai une fois la course close.</summary>
    public bool Over => over;

    /// <summary>Couloirs de la manche.</summary>
    public int Lanes => plan != null ? plan.Lanes : 0;

    public bool Racing(int playerIndex)
    {
      return lane != null && playerIndex < lane.Length && lane[playerIndex] >= 0;
    }

    public int LaneOf(int playerIndex)
    {
      return Racing(playerIndex) ? lane[playerIndex] : -1;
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

    /// <summary>Vrai pour un archer tombe avant la ligne.</summary>
    public bool Gone(int playerIndex)
    {
      return gone != null && playerIndex < gone.Length && gone[playerIndex];
    }

    /// <summary>Part de piste parcourue, de zero a un.</summary>
    public float Progress(int playerIndex)
    {
      if (plan == null || !Racing(playerIndex))
      {
        return 0f;
      }

      if (Rank(playerIndex) > 0)
      {
        return 1f;
      }

      Player player = Find(playerIndex);

      if (player == null)
      {
        return progressAtDeath != null ? progressAtDeath[playerIndex] : 0f;
      }

      float start = plan.SpawnX();
      float finish = plan.FinishColumn * RaceTrack.CELL;

      return MathHelper.Clamp((player.X - start) / Math.Max(1f, finish - start), 0f, 1f);
    }

    private float[] progressAtDeath;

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

      lane = new int[slots];
      rank = new int[slots];
      finished = new float[slots];
      gone = new bool[slots];
      progressAtDeath = new float[slots];

      for (int i = 0; i < slots; i++)
      {
        lane[i] = -1;
      }

      goals.Clear();
      clock = 0f;
      sinceFirst = 0f;
      epilogue = EPILOGUE;
      crossed = 0;
      over = false;
      ended = false;

      Level level = Session.CurrentLevel;

      level.Add(new VersusStart(Session));

      if (plan == null)
      {
        // Le niveau engendre a echoue et l'on joue sur une salle ordinaire : on se
        // rabat sur l'apparition du jeu, faute de couloirs ou placer qui que ce soit.
        Players = SpawnPlayersFFA();
        return;
      }

      Players = SpawnRacers(level);

      camX = 0f;
      zoom = FitZoom;
      camY = CameraY(zoom);

      for (int i = 0; i < plan.Lanes; i++)
      {
        float height = plan.Interior * RaceTrack.CELL;
        float middle = plan.CeilingRow(i) * RaceTrack.CELL + height / 2f;

        var goal = new RaceGoal(i,
            new Vector2(plan.FinishColumn * RaceTrack.CELL + RaceTrack.CELL / 2f, middle),
            height);

        goal.OnCross = Cross;

        level.Add(goal);
        goals.Add(goal);
      }

      if (TFModFortRiseRaceModule.Settings.RaceWall)
      {
        wall = new RaceWall(plan.HeightPixels);
        level.Add(wall);
      }
      else
      {
        wall = null;
      }

      level.Add(new RaceHud(this));
    }

    /// <summary>
    /// Un archer par couloir, dans l'ordre des manettes.
    ///
    /// L'ordre importe peu, sa STABILITE beaucoup : le couloir du haut doit rester
    /// celui du meme joueur d'une manche a l'autre, sans quoi on passe chaque depart a
    /// se chercher au lieu de courir.
    /// </summary>
    private int SpawnRacers(Level level)
    {
      int next = 0;

      for (int i = 0; i < TFGame.Players.Length; i++)
      {
        if (!TFGame.Players[i] || next >= plan.Lanes)
        {
          continue;
        }

        lane[i] = next;

        var position = new Vector2(plan.SpawnX(), plan.SpawnY(next) + 2f);

        level.Add(new Player(i, position, Allegiance.Neutral, Allegiance.Neutral,
            Session.GetPlayerInventory(i), Session.GetSpawnHatState(i), true, true, true));

        next++;
      }

      return next;
    }

    public override void OnRoundStart()
    {
      base.OnRoundStart();

      foreach (RaceGoal goal in goals)
      {
        goal.Open();
      }

      if (wall != null)
      {
        wall.Live = true;
      }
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

      Camera(level);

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

      Sweep();

      if (Left() == 0 || (crossed > 0 && sinceFirst >= GRACE) || clock >= LIMIT)
      {
        Close();
      }
    }

    /// <summary>Note les archers disparus, pour ne pas les attendre.</summary>
    private void Sweep()
    {
      for (int i = 0; i < lane.Length; i++)
      {
        if (lane[i] < 0 || rank[i] > 0 || gone[i])
        {
          continue;
        }

        Player player = Find(i);

        if (player == null || player.Dead)
        {
          gone[i] = true;
        }
        else
        {
          progressAtDeath[i] = Progress(i);
        }
      }
    }

    /// <summary>Coureurs encore en piste.</summary>
    private int Left()
    {
      int count = 0;

      for (int i = 0; i < lane.Length; i++)
      {
        if (lane[i] >= 0 && rank[i] == 0 && !gone[i])
        {
          count++;
        }
      }

      return count;
    }

    /// <summary>
    /// Un archer coupe la ligne.
    ///
    /// Il quitte la piste aussitot : le laisser sur place le ferait pousser par le mur,
    /// gener les suivants, et surtout la camera devrait continuer a le compter alors
    /// qu'il n'a plus rien a faire. Sa place au classement, elle, est acquise.
    /// </summary>
    private void Cross(Player player, int laneIndex)
    {
      int index = player.PlayerIndex;

      if (index < 0 || index >= rank.Length || rank[index] > 0)
      {
        return;
      }

      crossed++;
      rank[index] = crossed;
      finished[index] = clock;

      Sounds.sfx_darkWorldGo.Play(player.X, 1f);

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

      if (wall != null)
      {
        wall.Live = false;
      }
    }

    /// <summary>
    /// Le point va au premier arrive, et a personne si personne n'arrive.
    ///
    /// Une course ou tout le monde s'est fait rattraper par le mur n'a pas de
    /// vainqueur ; donner le point au moins mauvais recompenserait la survie, ce que ce
    /// mode ne mesure pas.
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

    /// <summary>Le zoom qui fait tenir tous les couloirs dans la hauteur de l'ecran.</summary>
    private float FitZoom
    {
      get
      {
        float fit = 240f / Math.Max(1f, plan.HeightPixels);
        return MathHelper.Clamp(fit, MIN_ZOOM, 1f);
      }
    }

    private float CameraY(float atZoom)
    {
      float visible = 240f / atZoom;
      return (plan.HeightPixels - visible) / 2f;
    }

    /// <summary>
    /// Ou regarder.
    ///
    /// **Avec le mur, la camera reste AUSSI LOIN EN ARRIERE QUE POSSIBLE.** Elle se cale
    /// sur le dernier tant que le meneur tient dans la fenetre, et n'avance que
    /// lorsqu'il n'y tient plus. C'est ce qui donne au mur sa regle implicite : il ne
    /// mord pas parce qu'on court moins vite, il mord parce qu'un ecran entier separe
    /// desormais le dernier du premier. Une camera calee sur le meneur, elle, aurait
    /// puni la moindre hesitation.
    ///
    /// **Sans le mur, elle cadre TOUT LE MONDE**, en dezoomant jusqu'a un plancher.
    /// C'est le prix a payer pour ne pousser personne : les archers retrecissent quand
    /// le groupe s'etire.
    /// </summary>
    private void Camera(Level level)
    {
      float targetZoom = FitZoom;
      float targetX = camX;

      if (!RoundStarted)
      {
        targetX = 0f;
      }
      else if (Bounds(out float first, out float last))
      {
        if (wall != null)
        {
          float visible = WinW / targetZoom;

          // Le meneur DOIT etre visible ; le dernier, tant qu'on peut. Le maximum des
          // deux contraintes donne exactement cela : la camera se cale sur le dernier
          // et n'est poussee que par le premier.
          targetX = Math.Max(last - visible + EDGE_MARGIN, first - EDGE_MARGIN);
        }
        else
        {
          float spread = last - first + 2f * GROUP_MARGIN;
          targetZoom = MathHelper.Clamp(Math.Min(targetZoom, WinW / Math.Max(1f, spread)),
              MIN_ZOOM, 1f);

          float visible = WinW / targetZoom;
          targetX = (first + last) / 2f - visible / 2f;
        }
      }

      zoom = Calc.Approach(zoom, targetZoom, ZOOM_SPEED * Engine.TimeMult);

      float window = WinW / zoom;
      targetX = MathHelper.Clamp(targetX, 0f, Math.Max(0f, plan.WidthPixels - window));

      // Avec le mur, la camera ne revient JAMAIS en arriere : le terrain deja parcouru
      // est derriere le mur, donc perdu, et le montrer a nouveau serait mentir.
      if (wall != null && targetX < camX)
      {
        targetX = camX;
      }

      camX = Calc.Approach(camX, targetX, CAM_SPEED * Engine.TimeMult);
      camY = CameraY(zoom);

      level.Camera.Zoom = zoom;
      level.Camera.Position = new Vector2(camX, camY);

      // Le jeu dessine une barre noire de deux pixels quand la camera n'est pas a
      // l'origine, gardee par un test d'origine nulle. Une origine minuscule fait
      // echouer le test sans deplacer la vue : elle est castee en entier dans la
      // matrice de la camera.
      level.Camera.Origin = new Vector2(0.0001f, 0f);

      if (wall != null)
      {
        wall.Edge = camX + WALL_LAG;
      }
    }

    /// <summary>Abscisses extremes des coureurs encore en piste.</summary>
    private bool Bounds(out float first, out float last)
    {
      first = float.MaxValue;
      last = float.MinValue;

      for (int i = 0; i < lane.Length; i++)
      {
        if (lane[i] < 0 || rank[i] > 0)
        {
          continue;
        }

        Player player = Find(i);

        if (player == null || player.Dead)
        {
          continue;
        }

        first = Math.Min(first, player.X);
        last = Math.Max(last, player.X);
      }

      return last > float.MinValue;
    }
  }
}
