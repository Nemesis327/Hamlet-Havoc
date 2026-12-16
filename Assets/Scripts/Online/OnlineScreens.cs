using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Interface du mode en ligne, ouverte par le bouton « EN LIGNE » du menu principal et construite en code :
/// - salon : connexion ou création du compte (API), palier et MMR, recherche d'un adversaire en partie classée
///   (change le MMR) ou amicale (deux files séparées du matchmaking) ;
/// - en partie : bandeau d'annonces, attente de l'adversaire, reconnexion, préréglages de village et d'armée ;
/// - fin de partie : l'écran de fin du combat local (<see cref="GameOverScreen"/>) avec victoire ou défaite, la raison,
///   l'évolution du MMR en partie classée et le tableau des manches, puis retour au menu ; connexion perdue : texte seul.
/// Le déroulé de la partie est dans <see cref="OnlineMatch"/>, la connexion dans <see cref="OnlineClient"/>.
/// Quitter l'écran pendant une partie (retour au menu, fermeture du jeu) l'abandonne.
/// </summary>
public class OnlineScreens : MonoBehaviour
{
    private const float NoticeSeconds = 6f;

    private OnlineClient client;
    private OnlineMatch online;
    private MatchController match;

    private GameObject lobby, loginView, registerView, accountView, queueView;
    private TextMeshProUGUI status, accountText, searchingText;
    private TMP_InputField loginName, loginPassword, registerPseudo, registerEmail, registerPassword;
    private readonly List<Selectable> lobbyControls = new List<Selectable>();

    private GameObject noticePanel, waitingScreen, reconnectScreen, presetsPanel, endScreen, resultScreen;
    private GameOverScreen result;
    private TextMeshProUGUI noticeText, waitingText, reconnectText, presetsTitle, endTitle, endBody;
    private readonly Button[] loadButtons = new Button[OnlinePresets.Slots];
    private float noticeUntil;
    private string reconnectStatus;
    private bool busy;

    /// <summary>Le bouton « EN LIGNE » apparaît dès que le jeu démarre (hors serveur de simulation).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), SimulationServer.Flag) < 0) MainMenuScreen.OnlineEntry = Open;
    }

    /// <summary>Ouvre le salon au-dessus des écrans du match.</summary>
    public static void Open(Transform menuScreen)
    {
        MatchScreens screens = menuScreen.GetComponentInParent<MatchScreens>();
        Transform parent = screens != null ? screens.transform : menuScreen.root;
        OnlineScreens existing = parent.GetComponentInChildren<OnlineScreens>(true);
        if (existing != null)
        {
            existing.gameObject.SetActive(true);
            existing.transform.SetAsLastSibling();
            return;
        }
        RectTransform root = UIFactory.CreateRect("Online", parent);
        UIFactory.Stretch(root);
        root.gameObject.AddComponent<OnlineScreens>();
    }

    private void Awake()
    {
        match = FindAnyObjectByType<MatchController>();
        client = new OnlineClient();
        client.MessageReceived += HandleMessage;
        client.StatusChanged += text => reconnectStatus = text;
        client.Disconnected += HandleDisconnected;
        Build();
        if (OnlineClient.IsLoggedIn) ShowAccount(); else ShowView(loginView);
    }

    private void OnDestroy()
    {
        if (online != null)
        {
            // Quitter pendant une partie, c'est l'abandonner (sinon l'adversaire attendrait 30 s pour rien).
            if (!online.Finished) client.Send(new MessageSimple("abandon"));
            online.Dispose();
        }
        client.Dispose();
        PhaseHud.CustomNames[1] = PhaseHud.CustomNames[2] = null;
    }

    // ------------------------------------------------------------------ salon

    private async void SubmitLogin()
    {
        if (busy) return;
        SetBusy(true, "Connexion…");
        string error = await client.Login(loginName.text.Trim(), loginPassword.text);
        if (this == null) return;
        loginPassword.text = string.Empty;
        SetBusy(false, error);
        if (error == null) ShowAccount();
    }

    private async void SubmitRegister()
    {
        if (busy) return;
        if (registerPassword.text.Length < 10) { status.text = "Mot de passe : au moins 10 caractères."; return; }
        SetBusy(true, "Création du compte…");
        string error = await client.Register(registerPseudo.text.Trim(), registerEmail.text.Trim(), registerPassword.text);
        if (this == null) return;
        registerPassword.text = string.Empty;
        SetBusy(false, error);
        if (error == null) ShowAccount();
    }

    private async void Search(bool ranked)
    {
        if (busy) return;
        SetBusy(true, "Connexion au serveur de jeu…");
        string error = client.IsConnected ? null : await client.Connect();
        if (this == null) return;
        SetBusy(false, error);
        if (error != null)
        {
            if (!OnlineClient.IsLoggedIn) ShowView(loginView);
            return;
        }
        client.Send(new MessageChercher(ranked));
        searchingText.text = "Recherche d'un adversaire en partie " + (ranked ? "classée" : "amicale")
                             + "…\nLa partie commence dès qu'un autre joueur cherche aussi.";
        // Une partie en cours (retour après une coupure) répond tout de suite par « partie_trouvee ».
        if (online == null) ShowView(queueView);
    }

    private void CancelSearch()
    {
        client.Send(new MessageSimple("annuler"));
        ShowAccount();
    }

    private void Logout()
    {
        _ = client.SignOut();
        ShowView(loginView);
    }

    /// <summary>Ferme le salon (hors partie) et revient au menu principal.</summary>
    private void Close()
    {
        if (online != null) return;
        Destroy(gameObject);
    }

    private void SetBusy(bool value, string message)
    {
        busy = value;
        status.text = message ?? string.Empty;
        foreach (Selectable control in lobbyControls) control.interactable = !value;
    }

    private void ShowAccount()
    {
        JoueurPublic account = OnlineClient.Account;
        accountText.text = "Connecté : <color=#F6BE4A>" + (account != null ? account.pseudo : "?") + "</color>"
                           + (account != null ? "\n" + OnlineRank.Label(account.palier, account.mmr) : string.Empty);
        ShowView(accountView);
    }

    private void ShowView(GameObject view)
    {
        loginView.SetActive(view == loginView);
        registerView.SetActive(view == registerView);
        accountView.SetActive(view == accountView);
        queueView.SetActive(view == queueView);
    }

    // ------------------------------------------------------------------ messages

    private void HandleMessage(ServerMessage message)
    {
        switch (message.type)
        {
            case "en_file": ShowView(queueView); status.text = string.Empty; return;
            case "file_quittee": ShowAccount(); return;
            case "partie_trouvee": StartOnlineMatch(message); break;
            case "erreur" when online == null: status.text = message.message; ShowAccount(); return;
        }
        online?.Handle(message);
    }

    private void StartOnlineMatch(ServerMessage message)
    {
        if (online == null)
        {
            MatchSimulator scene = MatchSimulator.Find();
            if (scene == null) { status.text = "Scène du jeu incomplète."; return; }
            online = new OnlineMatch(scene, client.Send);
            online.Notice += ShowNotice;
            online.Changed += Refresh;
        }
        online.Ranked = message.classee;
        client.InMatch = true;
        PhaseHud.CustomNames[1] = OnlineClient.Account != null ? OnlineClient.Account.pseudo : "Vous";
        PhaseHud.CustomNames[2] = message.adversaire != null ? message.adversaire.pseudo : "Adversaire";
        lobby.SetActive(false);
        transform.SetAsLastSibling();
    }

    private void HandleDisconnected(string reason)
    {
        reconnectStatus = null;
        if (online != null && !online.Finished)
        {
            ShowEnd("CONNEXION PERDUE", reason);
            return;
        }
        if (online == null)
        {
            status.text = reason;
            if (OnlineClient.IsLoggedIn) ShowAccount(); else ShowView(loginView);
        }
    }

    // ------------------------------------------------------------------ en partie

    private void Update()
    {
        online?.Update();
        RefreshOverlays();
        if (noticePanel.activeSelf && Time.unscaledTime > noticeUntil) noticePanel.SetActive(false);
        if (lobby.activeSelf) HandleLobbyKeys();
    }

    private void RefreshOverlays()
    {
        bool paused = match != null && match.IsPaused;
        bool playing = online != null && !online.Finished;
        reconnectText.text = reconnectStatus ?? string.Empty;
        reconnectScreen.SetActive(playing && reconnectStatus != null);
        waitingScreen.SetActive(playing && online.Waiting && !paused && reconnectStatus == null);
        if (playing && online.Waiting)
            waitingText.text = "En attente de " + online.OpponentName + "…";

        bool presets = playing && !online.Waiting && !paused
                       && (online.Phase == OnlineMatch.Construction || online.Phase == OnlineMatch.Army);
        presetsPanel.SetActive(presets);
        if (presets)
        {
            bool village = online.Phase == OnlineMatch.Construction;
            presetsTitle.text = village ? "VILLAGES ENREGISTRÉS" : "ARMÉES ENREGISTRÉES";
            for (int i = 0; i < loadButtons.Length; i++)
                loadButtons[i].interactable = village ? OnlinePresets.HasVillage(i + 1) : OnlinePresets.HasArmy(i + 1);
        }
    }

    private void Refresh()
    {
        if (online == null || !online.Finished) return;
        string title = online.Winner == 1 ? "VICTOIRE !" : online.Winner == 2 ? "DÉFAITE" : "PARTIE INTERROMPUE";
        string reason;
        switch (online.EndReason)
        {
            case "abandon": reason = online.Winner == 1 ? online.OpponentName + " a abandonné." : "Vous avez abandonné."; break;
            case "deconnexion":
                reason = online.Winner == 1 ? online.OpponentName + " s'est déconnecté." : "Vous avez été déconnecté trop longtemps.";
                break;
            case "victoire": reason = online.Winner == 1 ? "Vous remportez le duel." : online.OpponentName + " remporte le duel."; break;
            default: reason = "La partie a été interrompue par le serveur."; break;
        }
        string rank = OnlineRank.Change(online.RankChange);
        if (rank == null && online.Ranked && online.Winner != 0) rank = "Résultat non enregistré au classement (serveur indisponible).";

        string body = reason + (rank != null ? "\n" + rank : string.Empty);
        if (match == null) { ShowEnd(title, body); return; }

        client.InMatch = false;
        resultScreen.SetActive(true);
        resultScreen.transform.SetAsLastSibling();
        result.Show(match, null, BackToMenu, title, body);
    }

    private void ShowEnd(string title, string body)
    {
        client.InMatch = false;
        endTitle.text = title;
        endBody.text = body;
        endScreen.SetActive(true);
        endScreen.transform.SetAsLastSibling();
    }

    private void BackToMenu()
    {
        if (match != null) match.ReturnToMenu(); // recharge la scène : cet écran disparaît avec elle
        else Destroy(gameObject);
    }

    private void ShowNotice(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        noticeText.text = text;
        noticePanel.SetActive(true);
        noticeUntil = Time.unscaledTime + NoticeSeconds;
    }

    private void LoadPreset(int slot)
    {
        if (online == null) return;
        if (online.Phase == OnlineMatch.Construction)
        {
            VillageData village = OnlinePresets.LoadVillage(slot);
            string error = village == null ? "Préréglage illisible." : online.LoadVillagePreset(village);
            ShowNotice(error ?? "Village " + slot + " chargé.");
        }
        else
        {
            string[] army = OnlinePresets.LoadArmy(slot);
            int wanted = army != null ? army.Length : 0;
            int bought = online.LoadArmyPreset(army);
            ShowNotice(bought == wanted
                ? "Armée " + slot + " chargée."
                : "Armée " + slot + " : " + bought + " troupe(s) sur " + wanted + " (nourriture ou arènes insuffisantes).");
        }
    }

    private void SavePreset(int slot)
    {
        if (online == null) return;
        if (online.Phase == OnlineMatch.Construction) OnlinePresets.SaveVillage(slot, online.CaptureVillage());
        else OnlinePresets.SaveArmy(slot, online.CaptureArmy());
        ShowNotice((online.Phase == OnlineMatch.Construction ? "Village" : "Armée") + " enregistré dans l'emplacement " + slot + ".");
    }

    // ------------------------------------------------------------------ clavier du salon

    private void HandleLobbyKeys()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || busy) return;
        if (keyboard.escapeKey.wasPressedThisFrame) { Close(); return; }

        if (keyboard.tabKey.wasPressedThisFrame) FocusNextField(keyboard.shiftKey.isPressed ? -1 : 1);
        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
        {
            if (loginView.activeSelf) SubmitLogin();
            else if (registerView.activeSelf) SubmitRegister();
        }
    }

    private void FocusNextField(int direction)
    {
        TMP_InputField[] fields = loginView.activeSelf
            ? new[] { loginName, loginPassword }
            : registerView.activeSelf ? new[] { registerPseudo, registerEmail, registerPassword } : null;
        if (fields == null) return;
        int current = System.Array.FindIndex(fields, f => f.isFocused);
        int next = ((current < 0 ? -direction : current) + direction + fields.Length) % fields.Length;
        fields[next].Select();
        fields[next].ActivateInputField();
    }

    // ------------------------------------------------------------------ construction de l'interface

    private void Build()
    {
        BuildLobby();

        noticePanel = PixelUI.CreateFrame("Notice", transform, PixelUI.PanelFill, PixelUI.GoldBorder).gameObject;
        RectTransform notice = (RectTransform)noticePanel.transform;
        notice.anchorMin = notice.anchorMax = new Vector2(0.5f, 0.8f);
        notice.sizeDelta = new Vector2(900f, 110f);
        noticePanel.GetComponent<Image>().raycastTarget = false;
        noticeText = UIFactory.CreateText("Text", notice, "", 24f, PixelUI.Parchment);
        noticeText.textWrappingMode = TextWrappingModes.Normal;
        UIFactory.Stretch(noticeText.rectTransform, 24f, 24f, 10f, 10f);
        noticePanel.SetActive(false);

        waitingScreen = Overlay("Waiting", new Color(0f, 0f, 0f, 0.45f), out waitingText);
        reconnectScreen = Overlay("Reconnect", new Color(0f, 0f, 0f, 0.75f), out reconnectText);
        BuildPresets();
        BuildEnd();
    }

    private void BuildLobby()
    {
        Image background = UIFactory.CreateImage("Lobby", transform, new Color(PixelUI.Night.r, PixelUI.Night.g, PixelUI.Night.b, 0.94f));
        UIFactory.Stretch(background.rectTransform);
        lobby = background.gameObject;

        Image panel = PixelUI.CreateFrame("Panel", lobby.transform, PixelUI.PanelFill, PixelUI.GoldBorder);
        RectTransform rect = panel.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(720f, 760f);
        VerticalLayoutGroup column = PixelLayout.AddColumn(panel.gameObject, 14f, new RectOffset(48, 48, 36, 36));
        column.childForceExpandWidth = true;

        UIFactory.SetSize(PixelUI.CreateTitle("Title", rect, "EN LIGNE", 54f, PixelUI.Gold), -1f, 70f);
        status = PixelUI.CreateTitle("Status", rect, "", 22f, PixelUI.Fire);
        status.textWrappingMode = TextWrappingModes.Normal;
        status.characterSpacing = 0f;
        UIFactory.SetSize(status, -1f, 60f);

        loginView = View(rect, "Login");
        loginName = Field(loginView.transform, "Pseudo ou email", false);
        loginPassword = Field(loginView.transform, "Mot de passe", true);
        LobbyButton(loginView.transform, "SE CONNECTER", PixelUI.FireFill, PixelUI.SwordIcon, SubmitLogin);
        LobbyButton(loginView.transform, "CRÉER UN COMPTE", PixelUI.SlateFill, PixelUI.StarIcon, () => ShowView(registerView));

        registerView = View(rect, "Register");
        registerPseudo = Field(registerView.transform, "Pseudo (3 à 32 caractères)", false);
        registerEmail = Field(registerView.transform, "Email", false);
        registerPassword = Field(registerView.transform, "Mot de passe (10 caractères ou plus)", true);
        LobbyButton(registerView.transform, "CRÉER LE COMPTE", PixelUI.FireFill, PixelUI.StarIcon, SubmitRegister);
        LobbyButton(registerView.transform, "J'AI DÉJÀ UN COMPTE", PixelUI.SlateFill, null, () => ShowView(loginView));

        accountView = View(rect, "Account");
        accountText = UIFactory.CreateText("Account", accountView.transform, "", 28f, PixelUI.Parchment);
        UIFactory.SetSize(accountText, -1f, 84f);
        LobbyButton(accountView.transform, "PARTIE CLASSÉE", PixelUI.FireFill, PixelUI.SwordIcon, () => Search(true));
        LobbyButton(accountView.transform, "PARTIE AMICALE", PixelUI.SlateFill, PixelUI.StarIcon, () => Search(false));
        LobbyButton(accountView.transform, "SE DÉCONNECTER", PixelUI.SlateFill, PixelUI.DoorIcon, Logout);

        queueView = View(rect, "Queue");
        searchingText = UIFactory.CreateText("Searching", queueView.transform,
            "Recherche d'un adversaire…\nLa partie commence dès qu'un autre joueur cherche aussi.", 24f, PixelUI.Parchment);
        searchingText.textWrappingMode = TextWrappingModes.Normal;
        UIFactory.SetSize(searchingText, -1f, 110f);
        LobbyButton(queueView.transform, "ANNULER", PixelUI.DangerFill, null, CancelSearch);

        RectTransform spacer = UIFactory.CreateRect("Spacer", rect);
        spacer.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
        lobbyControls.Add(PixelUI.CreateButton(rect, "RETOUR AU MENU", PixelUI.SlateFill, PixelUI.WoodBorder, PixelUI.DoorIcon, 64f, 26f, Close));
    }

    private static GameObject View(Transform parent, string name)
    {
        RectTransform view = UIFactory.CreateRect(name, parent);
        PixelLayout.AddColumn(view.gameObject, 12f, new RectOffset(0, 0, 0, 0)).childForceExpandWidth = true;
        view.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return view.gameObject;
    }

    private void LobbyButton(Transform parent, string text, Color fill, string[] icon, UnityEngine.Events.UnityAction onClick) =>
        lobbyControls.Add(PixelUI.CreateButton(parent, text, fill, PixelUI.WoodBorder, icon, 64f, 26f, onClick));

    private TMP_InputField Field(Transform parent, string placeholder, bool password)
    {
        Image background = PixelUI.CreateSmallFrame(placeholder + " Field", parent, PixelUI.CardFill, PixelUI.WoodBorder);
        UIFactory.SetSize(background, -1f, 56f);
        RectTransform area = UIFactory.CreateRect("Text Area", background.transform);
        UIFactory.Stretch(area, 20f, 20f, 8f, 8f);
        area.gameObject.AddComponent<RectMask2D>();

        TextMeshProUGUI hint = UIFactory.CreateText("Placeholder", area, placeholder, 24f, PixelUI.Muted, TextAlignmentOptions.Left);
        hint.fontStyle = FontStyles.Italic;
        UIFactory.Stretch(hint.rectTransform);
        TextMeshProUGUI text = UIFactory.CreateText("Text", area, "", 24f, PixelUI.Parchment, TextAlignmentOptions.Left);
        text.overflowMode = TextOverflowModes.Overflow;
        UIFactory.Stretch(text.rectTransform);

        TMP_InputField field = background.gameObject.AddComponent<TMP_InputField>();
        field.textViewport = area;
        field.textComponent = text;
        field.placeholder = hint;
        field.targetGraphic = background;
        field.characterLimit = 128;
        field.contentType = password ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
        field.lineType = TMP_InputField.LineType.SingleLine;
        lobbyControls.Add(field);
        return field;
    }

    private GameObject Overlay(string name, Color color, out TextMeshProUGUI text)
    {
        Image background = UIFactory.CreateImage(name, transform, color); // bloque les clics sur le jeu
        UIFactory.Stretch(background.rectTransform);
        text = PixelUI.CreateTitle("Text", background.transform, "", 40f, PixelUI.Parchment);
        UIFactory.Stretch(text.rectTransform, 40f, 40f, 0f, 0f);
        background.gameObject.SetActive(false);
        return background.gameObject;
    }

    private void BuildPresets()
    {
        Image panel = PixelUI.CreateFrame("Presets", transform, PixelUI.PanelFill, PixelUI.WoodBorder);
        RectTransform rect = panel.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(16f, 40f);
        rect.sizeDelta = new Vector2(330f, 290f);
        presetsPanel = panel.gameObject;
        PixelLayout.AddColumn(presetsPanel, 8f, new RectOffset(18, 18, 16, 16)).childForceExpandWidth = true;

        presetsTitle = PixelUI.CreateTitle("Title", rect, "", 18f, PixelUI.Gold);
        presetsTitle.characterSpacing = 1f;
        UIFactory.SetSize(presetsTitle, -1f, 30f);
        for (int slot = 1; slot <= OnlinePresets.Slots; slot++)
        {
            int index = slot;
            RectTransform row = PixelLayout.Row(rect, 8f);
            UIFactory.SetSize(row, -1f, 52f);
            HorizontalLayoutGroup layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.childForceExpandWidth = true;
            layout.childControlWidth = true;
            loadButtons[slot - 1] = PixelUI.CreateButton(row, "CHARGER " + slot, PixelUI.SlateFill, PixelUI.WoodBorder, null, 52f, 18f,
                () => LoadPreset(index));
            PixelUI.CreateButton(row, "ENREG. " + slot, PixelUI.CardFill, PixelUI.WoodBorder, null, 52f, 18f, () => SavePreset(index));
        }
        presetsPanel.SetActive(false);
    }

    private void BuildEnd()
    {
        Image background = UIFactory.CreateImage("End", transform, PixelUI.Night);
        UIFactory.Stretch(background.rectTransform);
        endScreen = background.gameObject;

        Image panel = PixelUI.CreateFrame("Panel", endScreen.transform, PixelUI.PanelFill, PixelUI.GoldBorder);
        RectTransform rect = panel.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(1000f, 720f);
        PixelLayout.AddColumn(panel.gameObject, 18f, new RectOffset(48, 48, 40, 40)).childForceExpandWidth = true;

        endTitle = PixelUI.CreateTitle("Title", rect, "", 72f, PixelUI.Gold);
        UIFactory.SetSize(endTitle, -1f, 100f);
        endBody = UIFactory.CreateText("Body", rect, "", 24f, PixelUI.Parchment);
        endBody.textWrappingMode = TextWrappingModes.Normal;
        endBody.overflowMode = TextOverflowModes.Overflow;
        endBody.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
        PixelUI.CreateButton(rect, "MENU PRINCIPAL", PixelUI.FireFill, PixelUI.GoldBorder, PixelUI.DoorIcon, 80f, 30f, BackToMenu);
        endScreen.SetActive(false);

        // Fin normale : même écran que le combat local, sur un fond opaque au-dessus du jeu.
        resultScreen = PixelUI.CreateBackdrop("Result", transform).gameObject;
        result = resultScreen.AddComponent<GameOverScreen>();
        resultScreen.SetActive(false);
    }
}
