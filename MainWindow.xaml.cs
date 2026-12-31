using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;
using CmlLib.Core.ProcessBuilder;

namespace TerraMaLauncher;

public partial class MainWindow : Window
{
    private readonly MinecraftLauncher _launcher;
    private readonly JELoginHandler _loginHandler = JELoginHandlerBuilder.BuildDefault();
    private readonly string _gameDirectory = LauncherPaths.GameDirectory;
    private readonly string _changelogText;
    private LauncherSettings _settings = new();
    private MSession? _session;
    private bool _busy;
    private bool _loadingSettings = true;
    private int _serverCheckGeneration;

    public MainWindow()
    {
        InitializeComponent();

        _launcher = new MinecraftLauncher(new MinecraftPath(_gameDirectory));
        ModsList.ItemsSource = ModCatalog.Entries;
        _changelogText = Changelog.ReadText();
        ChangelogList.ItemsSource = Changelog.Parse(_changelogText);
        LoadSettings();
        ServerAddressLabel.Text = SelectedServerAddress;
        SetSocialLink(DiscordButton, ServerConfig.DiscordUrl);
        SetSocialLink(YouTubeButton, ServerConfig.YouTubeUrl);
        SetSocialLink(InstagramButton, ServerConfig.InstagramUrl);
        UpdatePlayButton();
    }

    private void LoadSettings()
    {
        try
        {
            _settings = LauncherSettings.Load();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException)
        {
            _settings = new LauncherSettings();
            SetNotice("Réglages illisibles, valeurs par défaut utilisées : " + exception.Message, false);
        }

        _loadingSettings = true;
        var installedMb = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024 * 1024);
        RamSlider.Maximum = Math.Clamp(installedMb / 512 * 512, 4096, 16384);
        RamSlider.Value = Math.Clamp(_settings.RamMb, LauncherSettings.MinimumRamMb, (int)RamSlider.Maximum);
        _settings.RamMb = (int)RamSlider.Value;
        ClassicServerButton.IsChecked = !_settings.UseDevelopmentServer;
        DevelopmentServerButton.IsChecked = _settings.UseDevelopmentServer;
        UpdateRamLabel();
        _loadingSettings = false;
    }

    private void RamSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loadingSettings || RamLabel is null)
            return;

        _settings.RamMb = (int)e.NewValue;
        UpdateRamLabel();
        try
        {
            _settings.Save();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            SetNotice("Impossible d’enregistrer le réglage : " + exception.Message, false);
        }
    }

    private void UpdateRamLabel() => RamLabel.Text = $"{_settings.RamMb / 1024.0:0.#} Go";

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (await CheckForUpdateAsync())
            return;

        await CheckServerAsync();
    }

    private async Task<bool> CheckForUpdateAsync()
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            var currentVersion = typeof(MainWindow).Assembly.GetName().Version ?? new Version(0, 0);
            var updateService = new LauncherUpdateService();
            var update = await updateService.CheckAsync(currentVersion, _changelogText, timeout.Token);
            if (update is null)
                return false;

            var message = update.IsNewerVersion
                ? $"La version {update.Version} de Terrama Launcher est disponible."
                : "Le changelog publié contient des nouveautés absentes de cette installation.";
            var choice = MessageBox.Show(
                this,
                message + " Voulez-vous effectuer la mise à jour ?",
                "Mise à jour disponible",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);
            if (choice != MessageBoxResult.Yes)
                return false;

            SetNotice("Téléchargement de la mise à jour…", true);
            using var downloadTimeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            await updateService.StartInstallerAsync(update, downloadTimeout.Token);
            Application.Current.Shutdown();
            return true;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException or OperationCanceledException or System.Text.Json.JsonException or System.ComponentModel.Win32Exception)
        {
            SetNotice("Vérification de la mise à jour impossible : " + exception.Message, false);
            return false;
        }
    }

    private void Navigate_Click(object sender, RoutedEventArgs e)
    {
        MainTabs.SelectedIndex = int.Parse((string)((RadioButton)sender).Tag);
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    // Une fenêtre sans bordure déborde de l'écran une fois agrandie : on compense.
    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        Root.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
    }

    private void CopyAddress_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(SelectedServerAddress);
            SetNotice("Adresse copiée.", true);
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            SetNotice("Le presse-papiers est occupé, réessaie.", false);
        }
    }

    private async void CheckStatus_Click(object sender, RoutedEventArgs e)
    {
        await CheckServerAsync();
    }

    private async Task CheckServerAsync()
    {
        var generation = ++_serverCheckGeneration;
        var serverAddress = SelectedServerAddress;
        CheckStatusButton.IsEnabled = false;
        SetServerState("Recherche du serveur…", MistBrush);
        try
        {
            if (!ServerAddress.TryParse(serverAddress, out var address, out var error))
                throw new InvalidDataException(error);

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(6));
            var status = await MinecraftStatusClient.PingAsync(address, timeout.Token);
            if (generation != _serverCheckGeneration)
                return;

            SetServerState("Serveur en ligne", (Brush)FindResource("GrassLightBrush"));
            ShowDetails(
                status.PlayersOnline.HasValue && status.PlayersMax.HasValue
                    ? $"{status.PlayersOnline} / {status.PlayersMax}"
                    : null,
                status.Motd);
        }
        catch (Exception exception) when (exception is SocketException or IOException or InvalidDataException or OperationCanceledException or System.Text.Json.JsonException)
        {
            if (generation != _serverCheckGeneration)
                return;

            SetServerState("Serveur hors ligne", (Brush)FindResource("AlertBrush"));
            ShowDetails(null, "Il ne répond pas pour le moment. Réessaie dans quelques minutes.");
        }
        finally
        {
            if (generation == _serverCheckGeneration)
                CheckStatusButton.IsEnabled = true;
        }
    }

    private async void ServerChoice_Checked(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings)
            return;

        _settings.UseDevelopmentServer = DevelopmentServerButton.IsChecked == true;
        ServerAddressLabel.Text = SelectedServerAddress;
        try
        {
            _settings.Save();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            SetNotice("Impossible d’enregistrer le serveur choisi : " + exception.Message, false);
        }

        if (IsLoaded)
            await CheckServerAsync();
    }

    private string SelectedServerAddress => ServerConfig.AddressFor(_settings.UseDevelopmentServer);

    private void SetServerState(string text, Brush color)
    {
        ServerStatusLabel.Text = text;
        ServerStatusDot.Fill = color;
    }

    private void ShowDetails(string? players, string? message)
    {
        PlayersLabel.Text = players ?? "";
        PlayersLabel.Visibility = PlayersCaption.Visibility = players is null ? Visibility.Collapsed : Visibility.Visible;
        MotdText.Text = message ?? "";
        MotdText.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private Brush MistBrush => (Brush)FindResource("MistBrush");

    private void SetNotice(string message, bool success)
    {
        StatusMessage.Text = message;
        StatusMessage.ToolTip = message;
        StatusMessage.Foreground = (Brush)FindResource(success ? "ChalkBrush" : "AlertBrush");
    }

    private void ShowAccount(MSession? session)
    {
        _session = session;
        AccountLabel.Text = session?.Username ?? "Pas connecté";
        AccountInitial.Text = string.IsNullOrEmpty(session?.Username) ? "?" : session.Username[..1].ToUpperInvariant();
        LoginButton.Content = session is null ? "Se connecter avec Microsoft" : "Se déconnecter";
    }

    private async void Login_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
            return;

        if (_session is not null)
        {
            SetBusy(true);
            try
            {
                await _loginHandler.Signout();
                ShowAccount(null);
            }
            catch (Exception exception)
            {
                SetNotice("Déconnexion impossible : " + exception.Message, false);
            }
            finally
            {
                SetBusy(false);
            }
            return;
        }

        SetBusy(true);
        SetNotice("Connexion Microsoft en cours…", true);
        try
        {
            ShowAccount(await _loginHandler.Authenticate());
            SetNotice("Compte Microsoft connecté.", true);
        }
        catch (JEAuthException exception) when (exception.Error == "NOT_FOUND")
        {
            await ForgetAccountAsync();
        }
        catch (Exception exception)
        {
            SetNotice("Connexion impossible : " + exception.Message, false);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void Play_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
            return;

        SetBusy(true);
        SetNotice("Préparation du jeu…", true);
        try
        {
            var version = await new ModPackInstaller()
                .InstallAsync(new Progress<string>(UpdateProgress), CancellationToken.None);

            var session = _session ?? await _loginHandler.Authenticate();
            ShowAccount(session);

            if (!ServerAddress.TryParse(SelectedServerAddress, out var address, out var error))
                throw new InvalidDataException(error);

            var options = new MLaunchOption
            {
                Session = session,
                ServerIp = address.Host,
                ServerPort = address.Port,
                MaximumRamMb = _settings.RamMb
            };
            var process = await _launcher.BuildProcessAsync(version, options);
            process.Start();
            SetNotice("Minecraft est lancé.", true);
        }
        catch (JEAuthException exception) when (exception.Error == "NOT_FOUND")
        {
            await ForgetAccountAsync();
        }
        catch (Exception exception)
        {
            SetNotice("Impossible de lancer Minecraft : " + exception.Message, false);
        }
        finally
        {
            SetBusy(false);
            UpdatePlayButton();
        }
    }

    // Sans déconnexion, le compte refusé resterait en mémoire et serait réutilisé.
    private async Task ForgetAccountAsync()
    {
        const string explanation = "Ce compte Microsoft n’a pas de profil Minecraft Java. Utilise le compte qui possède le jeu ; " +
            "si tu viens de l’avoir, ouvre une fois le launcher officiel pour choisir ton pseudo.";
        ShowAccount(null);
        SetNotice(explanation, false);
        try
        {
            await _loginHandler.SignoutWithBrowser();
        }
        catch (Exception exception)
        {
            SetNotice(explanation + " Déconnexion impossible : " + exception.Message, false);
        }
    }

    private void UpdateProgress(string message)
    {
        SetNotice(message, true);
    }

    private void UpdatePlayButton()
    {
        var installed = Directory.Exists(Path.Combine(_gameDirectory, "versions"));
        PlayButton.Content = installed ? "Jouer" : "Installer et jouer";
        PlayButton.FontSize = installed ? 30 : 23;
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        PlayButton.IsEnabled = !busy;
        ClassicServerButton.IsEnabled = !busy;
        DevelopmentServerButton.IsEnabled = !busy;
        LoginButton.IsEnabled = !busy;
        RamSlider.IsEnabled = !busy;
        ProgressBar.Visibility = busy ? Visibility.Visible : Visibility.Hidden;
        ProgressBar.IsIndeterminate = busy;
    }

    private void OpenGameFolder_Click(object sender, RoutedEventArgs e)
    {
        OpenFolder(_gameDirectory);
    }

    private void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            SetNotice("Impossible d’ouvrir le dossier : " + exception.Message, false);
        }
    }

    private static void SetSocialLink(Button button, string url)
    {
        if (url.Length > 0)
            return;

        button.IsEnabled = false;
        button.ToolTip = $"{button.ToolTip} : bientôt";
    }

    private void OpenDiscord_Click(object sender, RoutedEventArgs e) => OpenLink(ServerConfig.DiscordUrl);

    private void OpenYouTube_Click(object sender, RoutedEventArgs e) => OpenLink(ServerConfig.YouTubeUrl);

    private void OpenInstagram_Click(object sender, RoutedEventArgs e) => OpenLink(ServerConfig.InstagramUrl);

    private void OpenMinecraftSite_Click(object sender, RoutedEventArgs e) => OpenLink("https://www.minecraft.net");

    private void OpenLink(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            SetNotice("Impossible d’ouvrir le lien : " + exception.Message, false);
        }
    }
}
