using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseTournament.Tournament
{
  /// <summary>
  /// Bouton "TOURNOI" sur l'écran de sélection de mode du menu principal,
  /// entre VERSUS et CO-OP. Ouvre l'écran de sélection des joueurs du tournoi.
  /// </summary>
  public class TournamentModeButton : MainModeButton
  {
    // Icône du bouton (une coupe), enregistrée par le module au démarrage. Si elle
    // manque, image reste null et le bouton se comporte comme avant : purement
    // textuel. Les champs image* servent alors de simple stockage pour les
    // animations de sélection que la classe de base pilote.
    private readonly Image image;
    private float imageScale = 1f;
    private float imageRotation;
    private float imageY;

    public TournamentModeButton(Vector2 position, Vector2 tweenFrom)
      : this(position, tweenFrom, "2-16 ARCHERS")
    {
    }

    protected TournamentModeButton(Vector2 position, Vector2 tweenFrom, string subtitle)
      : base(position, tweenFrom, "TOURNAMENT", subtitle)
    {
      Subtexture icon = TFModFortRiseTournamentModule.TournamentIcon;
      if (icon == null)
        return;

      image = new Image(icon, null);
      image.CenterOrigin();
      Add(image);
    }

    public override void Render()
    {
      // Comme FightButton : le contour détache l'icône du fond du menu.
      if (image != null)
        image.DrawOutline(1);

      base.Render();
    }

    // On laisse la base gérer OnConfirm (animation de "pression" du bouton, son),
    // qui appellera MenuAction ensuite — même timing que le bouton VERSUS.
    // Le menu entier est de toute façon abandonné quand on ouvre le tournoi, donc
    // aucun risque de bouton "resté pressé".

    protected override void MenuAction()
    {
      // Plus de blocage sur le nombre de joueurs : l'ecran de selection permet
      // d'en ajouter (Y), il doit donc rester accessible meme avec un fichier
      // absent ou incomplet.

      if (MainMenu != null)
      {
        // Rejoue l'animation de sortie du menu (logo + boutons), puis bascule vers
        // la scène du tournoi, exactement comme le bouton VERSUS.
        MainMenu.Add(new TournamentEnterTransition(MainMenu));
      }
      else
      {
        MyVersusModeButton.OpenTournamentMode();
      }
    }

    // Titre un peu plus petit que VERSUS/CO-OP pour tenir entre les deux.
    public override float BaseTextScale
    {
      get { return 1.3f; }
    }

    public override float BaseScale
    {
      get { return 1f; }
    }

    // La classe de base anime l'icone via ces trois proprietes (agrandissement a
    // la selection, rotation, remontee). On les repercute sur l'Image quand elle
    // existe, sinon on se contente de memoriser la valeur.
    public override float ImageScale
    {
      get { return imageScale; }
      set
      {
        imageScale = value;
        if (image != null) image.Scale = Vector2.One * value;
      }
    }

    public override float ImageRotation
    {
      get { return imageRotation; }
      set
      {
        imageRotation = value;
        if (image != null) image.Rotation = value;
      }
    }

    public override float ImageY
    {
      get { return imageY; }
      set
      {
        imageY = value;
        if (image != null) image.Y = value;
      }
    }
  }

  /// <summary>
  /// Version reduite du bouton, a l'echelle du petit bouton CO-OP de TF.EX : quand
  /// TF.EX est charge, son bouton NETPLAY occupe le centre de la rangee et trois grands
  /// boutons ne tiennent plus (le titre agrandi du bouton choisi recouvre ses voisins).
  /// Les proprietes rendent des constantes : la classe de base peut les lire des son
  /// constructeur, avant tout champ de la sous-classe.
  /// </summary>
  public class CompactTournamentModeButton : TournamentModeButton
  {
    private const float CompactScale = 0.65f;

    public CompactTournamentModeButton(Vector2 position, Vector2 tweenFrom)
      : base(position, tweenFrom, "")
    {
    }

    public override float BaseScale => CompactScale;
    public override float BaseTextScale => 1f;
    public override float AddYMult => CompactScale;
    public override bool Rotate => false;

    // Le titre passe de BaseTextScale a BaseTextScale + 1 quand le bouton est choisi :
    // a x2, "TOURNAMENT" sortait de l'ecran a droite. On le borne a x1.4, et on le
    // pousse vers la gauche s'il deborde encore du bord (320).
    private const float SelectedTextScale = 1.4f;
    private const float RightLimit = 316f;
    private static readonly System.Reflection.FieldInfo TitleField =
      typeof(MainModeButton).GetField("title", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

    public override void Update()
    {
      base.Update();
      if (!(TitleField?.GetValue(this) is OutlineText title))
        return;

      if (title.Scale.X > SelectedTextScale)
        title.Scale = Vector2.One * SelectedTextScale;

      float halfWidth = TFGame.Font.MeasureString("TOURNAMENT").X * title.Scale.X / 2f;
      float overflow = X + halfWidth - RightLimit;
      title.X = overflow > 0f ? -overflow : 0f;
    }
  }
}
