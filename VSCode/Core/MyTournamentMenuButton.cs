using System.Collections.Generic;
using System.Reflection;
using FortRise;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;
using TFModFortRiseTournament.Tournament;

namespace TFModFortRiseTournament
{
  /// <summary>
  /// Injecte un bouton "TOURNOI" sur l'écran de mode du menu principal, entre les
  /// boutons VERSUS (FightButton) et CO-OP (CoOpButton), et le câble dans la
  /// navigation clavier/manette (Versus &lt;-&gt; Tournoi &lt;-&gt; Coop).
  /// </summary>
  public class MyTournamentMenuButton : IHookable
  {
    // Positions de la rangée de mode (on écarte un peu Versus/Coop pour insérer Tournoi).
    private static readonly Vector2 FightPos = new Vector2(75f, 140f);
    private static readonly Vector2 TournamentPos = new Vector2(160f, 140f);
    private static readonly Vector2 CoopPos = new Vector2(245f, 140f);

    // Avec TF.EX (DShad.TF.EX), le centre de la rangee est pris par son bouton NETPLAY
    // (220,140) et le Coop devient un petit bouton (290,180). Trois grands boutons n'y
    // tiennent pas (essaye : le titre agrandi du bouton choisi recouvre ses voisins) :
    // un petit bouton Tournoi va dans la colonne de droite, au-dessus du petit Coop.
    private static readonly Vector2 TournamentPosEx = new Vector2(290f, 120f);

    // Champ prive "toAdd" de Monocle.Layer : les entites ajoutees mais pas encore
    // inserees. CreateMain y depose ses boutons, et d'autres mods (TF.EX, TF.Replay)
    // les y cherchent dans leur propre postfix.
    private static readonly FieldInfo LayerToAddField =
      typeof(Layer).GetField("toAdd", BindingFlags.NonPublic | BindingFlags.Instance);

    // Champ privé "tweenTo" de MainModeButton (cible du tween d'entrée).
    private static readonly FieldInfo TweenToField =
      typeof(MainModeButton).GetField("tweenTo", BindingFlags.NonPublic | BindingFlags.Instance);

    // Quand on revient du tournoi, on veut rejouer l'animation d'entrée du menu.
    private static bool playReturnAnimation;

    public static void Load(IHarmony harmony)
    {
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(MainMenu), nameof(MainMenu.CreateMain)),
          // En dernier : TF.EX remplace le bouton Coop dans son propre postfix, et l'ordre
          // des postfixes entre mods change a chaque lancement.
          postfix: new HarmonyMethod(CreateMain_patch) { priority = Priority.Last }
      );
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(MainMenu), nameof(MainMenu.Begin)),
          postfix: new HarmonyMethod(Begin_patch)
      );
    }

    /// <summary>
    /// Demande que le prochain MainMenu rejoue l'animation d'entrée (retour du tournoi).
    /// </summary>
    public static void RequestReturnAnimation()
    {
      playReturnAnimation = true;
    }

    private static void Begin_patch(MainMenu __instance)
    {
      MainMenu self = __instance;

      // Si un tournoi est ENCORE actif au moment où un MainMenu se crée, c'est un retour
      // non désiré du flux versus : "back" depuis l'écran de map, ou "quit" du pause
      // pendant un match. Nos sorties volontaires (abandon/fin du tournoi) mettent
      // TournamentSession.Current à null AVANT, donc elles ne sont pas concernées.
      // -> on renvoie vers le bracket du tournoi au lieu du menu.
      if (TournamentSession.Current != null && TournamentSession.Current.IsActive)
      {
        Engine.Instance.Scene = new TournamentScene(new TournamentBracketScene());
        return;
      }

      if (!playReturnAnimation)
        return;
      playReturnAnimation = false;

      // Les boutons de mode reviennent en volant (depuis leur position hors-écran).
      if (self.Layers.ContainsKey(-1))
      {
        foreach (var item in self.Layers[-1].GetList<MenuItem>())
          item.TweenIn();
      }

      // Le logo TowerFall revient.
      if (self.Logo != null)
      {
        self.Logo.StartOut();
        self.Logo.TweenIn(false);
      }
    }

    /// <summary>
    /// Boutons du menu, en attente d'insertion ou deja inseres. Surtout ne PAS appeler
    /// UpdateEntityLists pour les trouver : cela vide les files "toAdd", et le postfix
    /// CreateMain de TF.Replay, qui y cherche le bouton Trials, plantait le jeu (NRE).
    /// </summary>
    private static List<MenuItem> MenuItems(MainMenu self)
    {
      var items = new List<MenuItem>();
      foreach (var layer in self.Layers.Values)
      {
        if (LayerToAddField?.GetValue(layer) is List<Entity> toAdd)
        {
          foreach (var entity in toAdd)
            if (entity is MenuItem m && !items.Contains(m))
              items.Add(m);
        }
        foreach (var m in layer.GetList<MenuItem>())
          if (!items.Contains(m))
            items.Add(m);
      }
      return items;
    }

    private static void CreateMain_patch(MainMenu __instance)
    {
      try
      {
        Inject(__instance);
      }
      catch (System.Exception e)
      {
        Logger.Error("Tournament button: injection failed: " + e);
      }
    }

    private static void Inject(MainMenu self)
    {
      FightButton fight = null;
      CoOpButton coop = null;
      MenuItem netplay = null;     // TF.EX : NetplayButton
      MenuItem compactCoop = null; // TF.EX : CompactCoOpButton
      foreach (var item in MenuItems(self))
      {
        string typeName = item.GetType().Name;
        if (fight == null && item is FightButton f)
          fight = f;
        else if (coop == null && item is CoOpButton c)
          coop = c;
        else if (netplay == null && typeName == "NetplayButton")
          netplay = item;
        else if (compactCoop == null && typeName == "CompactCoOpButton")
          compactCoop = item;
      }

      if (fight == null)
      {
        Logger.Info("Tournament button: could not find the Versus button, skipping injection");
        return;
      }

      if (netplay != null)
      {
        // Disposition TF.EX : Versus / Netplay, et a droite Tournoi au-dessus de Coop.
        var tournamentEx = new CompactTournamentModeButton(TournamentPosEx, new Vector2(480f, TournamentPosEx.Y));
        self.Add(tournamentEx);

        netplay.RightItem = tournamentEx;
        tournamentEx.LeftItem = netplay;
        if (compactCoop != null)
        {
          tournamentEx.DownItem = compactCoop;
          compactCoop.UpItem = tournamentEx;
        }
        else
        {
          tournamentEx.DownItem = netplay.DownItem;
        }

        Logger.Info("Tournament mode button injected above Coop (TF.EX layout)");
        return;
      }

      if (coop == null)
      {
        Logger.Info("Tournament button: could not find the Coop button, skipping injection");
        return;
      }

      // Écarter Versus et Coop pour faire de la place au centre.
      // TweenIn (appelé après CreateMain) utilise le champ privé tweenTo comme cible.
      if (TweenToField != null)
      {
        TweenToField.SetValue(fight, FightPos);
        TweenToField.SetValue(coop, CoopPos);
      }

      // Créer le bouton tournoi (glisse depuis le bas comme cible centrale).
      var tournament = new TournamentModeButton(TournamentPos, new Vector2(160f, 300f));
      self.Add(tournament);

      // Câbler la navigation horizontale : Versus <-> Tournoi <-> Coop.
      fight.RightItem = tournament;
      tournament.LeftItem = fight;
      tournament.RightItem = coop;
      coop.LeftItem = tournament;

      // Navigation verticale : descendre depuis le tournoi rejoint la même destination
      // que Coop (sous-boutons Options/Trials/etc.).
      tournament.DownItem = coop.DownItem;

      Logger.Info("Tournament mode button injected between Versus and Coop");
    }
  }
}
