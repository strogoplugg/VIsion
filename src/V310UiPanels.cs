using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ReVIvedRadmin
{
    public partial class MainWindow
    {
        private AtomicConfigStore<LauncherConfig> _cfgStore;
        private CancellationTokenSource _updateCts;
        private Button _btnUpdateCancel;
        private Button _btnStreamerFooter;
        private TextBlock _chkSessionBadge;

        // Feature A: Friends Room UI refs
        private StackPanel _roomParticipantsPanel;
        private StackPanel _roomMismatchPanel;
        private TextBlock _roomHeaderMeta;
        private TextBlock _roomNextActionTitle;
        private TextBlock _roomNextActionHint;

        // Feature B: Resume Last Session UI refs
        private TextBlock _resumeTitleText;
        private TextBlock _resumeMetaText;
        private Button _resumeBtn;

        // Feature C: Streamer Mode & Safe Report UI refs
        private CheckBox _chkStreamerSettings;
        private TextBlock _streamerHintText;
        private TextBox _setLauncherDirBox;

        // Feature D: Recovery Center UI refs
        private StackPanel _recoverySnapsPanel;
        private StackPanel _recoveryBackupsPanel;
        private StackPanel _recoveryDiagPanel;
        private TextBlock _recoveryStatusText;

        // Feature E: Profile Privacy UI refs
        private RadioButton _rbProfileLocal;
        private RadioButton _rbProfilePublic;
        private CheckBox _chkExternalCdnConsent;
        private TextBlock _privacyStatusText;

        private void InitV310Services()
        {
            StructuredLogger.Initialize(_dataDir);
            _cfgStore = new AtomicConfigStore<LauncherConfig>(_cfgPath);
        }

        private void SyncPrivacyToSocialService()
        {
            if (_social == null || _cfg == null) return;
            _social.IsPublicProfileEnabled = string.Equals(_cfg.ProfileVisibility, "public", StringComparison.OrdinalIgnoreCase);
            _social.AllowExternalImageUpload = _cfg.ExternalImageUploadConsent;
        }

        private void RecordLastSession(string host, int port, string serverName)
        {
            if (_cfg == null || string.IsNullOrWhiteSpace(host)) return;
            _cfg.LastSessionHost = host.Trim();
            _cfg.LastSessionPort = port > 0 ? port : 7777;
            _cfg.LastSessionName = string.IsNullOrWhiteSpace(serverName) ? (host.Trim() + ":" + _cfg.LastSessionPort) : serverName.Trim();
            _cfg.LastSessionUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            _cfg.LastSessionNetworkType = FriendsRoomService.DetectNetworkLabel(host);

            var participants = new List<string>();
            if (_me != null && _me.Ok)
                participants.Add(string.IsNullOrWhiteSpace(_me.DisplayName) ? _me.Username : _me.DisplayName);
            if (_me != null && _me.Friends != null)
            {
                foreach (var f in _me.Friends.Where(x => x != null && !string.Equals(x.Status, "offline", StringComparison.OrdinalIgnoreCase)).Take(5))
                    participants.Add(string.IsNullOrWhiteSpace(f.DisplayName) ? f.Username : f.DisplayName);
            }
            _cfg.LastSessionParticipants = participants;
            SaveConfig();
            RefreshResumeLastSessionCard();
        }

        // =====================================================================
        // FEATURE B: "ПРОДОЛЖИТЬ ПРОШЛУЮ СЕССИЮ" (RESUME LAST SESSION CARD)
        // =====================================================================
        private UIElement BuildResumeLastSessionCard()
        {
            var body = new StackPanel();
            _resumeTitleText = new TextBlock
            {
                Text = L.T("resume_empty"),
                Foreground = TextMain,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            };
            _resumeMetaText = new TextBlock
            {
                Text = "",
                Foreground = TextSub,
                FontSize = 12,
                Margin = new Thickness(0, 4, 0, 10),
                TextWrapping = TextWrapping.Wrap
            };

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal };
            _resumeBtn = MakeButton(L.T("resume_btn"), Primary, 148, 34);
            _resumeBtn.Click += (s, e) => ResumeLastSessionOnUserClick();
            btnRow.Children.Add(_resumeBtn);

            var btnOpenRoom = MakeButton(L.T("room_title"), BgInput, 152, 34);
            btnOpenRoom.Margin = new Thickness(8, 0, 0, 0);
            btnOpenRoom.Click += (s, e) => SelectPage(5);
            btnRow.Children.Add(btnOpenRoom);

            body.Children.Add(_resumeTitleText);
            body.Children.Add(_resumeMetaText);
            body.Children.Add(btnRow);

            RefreshResumeLastSessionCard();
            return MakeCard(L.T("resume_title"), body, "recent");
        }

        private void RefreshResumeLastSessionCard()
        {
            if (_resumeTitleText == null || _resumeMetaText == null || _resumeBtn == null) return;
            bool sm = _cfg != null && _cfg.StreamerMode;

            string host = _cfg != null ? (_cfg.LastSessionHost ?? "").Trim() : "";
            int port = _cfg != null && _cfg.LastSessionPort > 0 ? _cfg.LastSessionPort : 7777;
            string name = _cfg != null ? (_cfg.LastSessionName ?? "").Trim() : "";
            string utc = _cfg != null ? (_cfg.LastSessionUtc ?? "").Trim() : "";
            var participants = _cfg != null && _cfg.LastSessionParticipants != null ? _cfg.LastSessionParticipants : new List<string>();

            // Fallback to existing connection history or favorites if LastSessionHost is empty
            if (string.IsNullOrEmpty(host) && _cfg != null)
            {
                ServerEntry pick = null;
                if (_cfg.ConnectionHistory != null && _cfg.ConnectionHistory.Count > 0) pick = _cfg.ConnectionHistory[0];
                else if (_cfg.FavoriteServers != null && _cfg.FavoriteServers.Count > 0) pick = _cfg.FavoriteServers[0];
                if (pick != null && !string.IsNullOrWhiteSpace(pick.Address))
                {
                    string[] ap = pick.Address.Split(':');
                    host = ap[0].Trim();
                    int pp;
                    if (ap.Length > 1 && int.TryParse(ap[1].Trim(), out pp) && pp > 0) port = pp;
                    name = string.IsNullOrWhiteSpace(pick.Name) ? pick.Address : pick.Name;
                    utc = pick.LastConnectedUtc ?? "";
                }
            }

            if (string.IsNullOrEmpty(host))
            {
                _resumeTitleText.Text = L.T("resume_empty");
                _resumeMetaText.Text = "";
                _resumeBtn.IsEnabled = false;
                return;
            }

            string shownHost = StreamerPrivacyService.MaskIp(host, sm);
            string shownName = StreamerPrivacyService.MaskIp(string.IsNullOrEmpty(name) ? (host + ":" + port) : name, sm);
            string netType = FriendsRoomService.DetectNetworkLabel(host);

            string timeLabel = "";
            DateTime dt;
            if (!string.IsNullOrEmpty(utc) && DateTime.TryParse(utc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out dt))
                timeLabel = dt.ToLocalTime().ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);

            var shownPeople = new List<string>();
            foreach (string p in participants)
                shownPeople.Add(sm ? "Player" : p);

            _resumeTitleText.Text = shownName + "  (" + shownHost + ":" + port + ")";
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(timeLabel)) parts.Add("Время: " + timeLabel);
            parts.Add(L.T("net_host_net") + ": " + netType);
            if (shownPeople.Count > 0) parts.Add("Участники: " + string.Join(", ", shownPeople.ToArray()));
            _resumeMetaText.Text = string.Join("  ·  ", parts.ToArray());
            _resumeBtn.IsEnabled = true;
        }

        private void ResumeLastSessionOnUserClick()
        {
            // Strictly user-initiated: never auto-connects without explicit click
            string host = _cfg != null ? (_cfg.LastSessionHost ?? "").Trim() : "";
            int port = _cfg != null && _cfg.LastSessionPort > 0 ? _cfg.LastSessionPort : 7777;
            if (string.IsNullOrEmpty(host) && _cfg != null && _cfg.ConnectionHistory != null && _cfg.ConnectionHistory.Count > 0)
            {
                string addr = _cfg.ConnectionHistory[0].Address ?? "";
                string[] ap = addr.Split(':');
                host = ap[0].Trim();
                int pp;
                if (ap.Length > 1 && int.TryParse(ap[1].Trim(), out pp) && pp > 0) port = pp;
            }
            if (string.IsNullOrEmpty(host)) return;

            if (_joinIp != null) _joinIp.Text = host;
            if (_joinPort != null) _joinPort.Text = port.ToString(CultureInfo.InvariantCulture);
            _cfg.LastJoinHost = host;
            _cfg.LastJoinPort = port;
            SaveConfig();
            RefreshJoinPingAsync();
            UpdateChecklist();
            LaunchGame(host, port.ToString(CultureInfo.InvariantCulture), _joinPass != null ? _joinPass.Password : "");
        }

        // =====================================================================
        // FEATURE A: "КОМНАТА ДРУЗЕЙ" (UNIFIED SESSION PREP SCREEN)
        // =====================================================================
        private UIElement BuildFriendsRoomCard()
        {
            var body = new StackPanel();

            _roomHeaderMeta = new TextBlock
            {
                Text = L.T("room_sub"),
                Foreground = TextSub,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            };
            body.Children.Add(_roomHeaderMeta);

            _roomParticipantsPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            body.Children.Add(_roomParticipantsPanel);

            _roomMismatchPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            body.Children.Add(_roomMismatchPanel);

            var nextBox = new Border
            {
                Background = BgInput,
                BorderBrush = BorderCol,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10, 12, 10)
            };
            var nextDock = new DockPanel();
            var btnRefreshRoom = MakeButton("↻", BgSidebar, 36, 32);
            btnRefreshRoom.ToolTip = L.T("fr_refresh");
            btnRefreshRoom.Click += (s, e) => { RefreshSocialState(false); RefreshFriendsRoomCard(); };
            DockPanel.SetDock(btnRefreshRoom, Dock.Right);
            nextDock.Children.Add(btnRefreshRoom);

            var nextTexts = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
            _roomNextActionTitle = new TextBlock { Text = "", Foreground = AccentGreen, FontSize = 13, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            _roomNextActionHint = new TextBlock { Text = "", Foreground = TextSub, FontSize = 12, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap };
            nextTexts.Children.Add(_roomNextActionTitle);
            nextTexts.Children.Add(_roomNextActionHint);
            nextDock.Children.Add(nextTexts);
            nextBox.Child = nextDock;
            body.Children.Add(nextBox);

            RefreshFriendsRoomCard();
            return MakeCard(L.T("room_title"), body, "friends");
        }

        private void RefreshFriendsRoomCard()
        {
            if (_roomParticipantsPanel == null || _roomMismatchPanel == null) return;
            bool sm = _cfg != null && _cfg.StreamerMode;
            bool isHosting = _serverProc != null && !_serverProc.HasExited;
            string myIp = !string.IsNullOrEmpty(_activeSidebarIp) ? _activeSidebarIp : _radminIp;
            string targetHost = _joinIp != null ? (_joinIp.Text ?? "").Trim() : (_cfg != null ? (_cfg.LastJoinHost ?? "") : "");
            int targetPort = _cfg != null && _cfg.LastJoinPort > 0 ? _cfg.LastJoinPort : 7777;
            if (_joinPort != null) int.TryParse((_joinPort.Text ?? "").Trim(), out targetPort);

            var eval = FriendsRoomService.EvaluateRoom(
                _me != null && _me.Ok ? _me.Username : "guest",
                _me != null && _me.Ok ? _me.DisplayName : L.T("not_logged_in"),
                SocialService.AppVersion,
                myIp,
                isHosting,
                targetHost,
                targetPort,
                _cfg != null && _cfg.WorldSync,
                _cfg != null ? _cfg.ActiveModProfile : "",
                _me != null ? _me.Friends : null,
                _me != null ? _me.RadminPeers : null);

            string shownHost = sm ? StreamerPrivacyService.MaskIp(eval.HostName, true) : eval.HostName;
            _roomHeaderMeta.Text = string.Format(CultureInfo.InvariantCulture,
                "Хозяин: {0}  ·  {1}: {2}  ·  Версия: v{3}",
                shownHost, L.T("net_host_net"), eval.NetworkLabel, eval.ExpectedVersion);

            _roomParticipantsPanel.Children.Clear();
            foreach (var p in eval.Participants)
            {
                var row = new Border
                {
                    Background = BgSidebar,
                    BorderBrush = p.VersionMatches ? BorderCol : AccentWarn,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 6, 10, 6),
                    Margin = new Thickness(0, 0, 0, 6)
                };
                var dock = new DockPanel();
                var badge = new TextBlock
                {
                    Text = p.StatusText + "  ·  v" + p.AppVersion + "  ·  " + p.NetworkType,
                    Foreground = p.VersionMatches ? AccentGreen : AccentWarn,
                    FontSize = 11.5,
                    VerticalAlignment = VerticalAlignment.Center
                };
                DockPanel.SetDock(badge, Dock.Right);
                dock.Children.Add(badge);

                string pName = sm ? StreamerPrivacyService.MaskUsername(p.DisplayName, true) : p.DisplayName;
                var title = new TextBlock
                {
                    Text = (p.IsHost ? "★ " : "• ") + pName + (p.IsHost ? " (Хост)" : ""),
                    Foreground = TextMain,
                    FontSize = 12.5,
                    FontWeight = p.IsHost ? FontWeights.SemiBold : FontWeights.Normal,
                    VerticalAlignment = VerticalAlignment.Center
                };
                dock.Children.Add(title);
                row.Child = dock;
                _roomParticipantsPanel.Children.Add(row);
            }

            _roomMismatchPanel.Children.Clear();
            foreach (string mm in eval.Mismatches)
            {
                _roomMismatchPanel.Children.Add(new TextBlock
                {
                    Text = "⚠ " + StreamerPrivacyService.MaskIp(mm, sm),
                    Foreground = AccentWarn,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 4)
                });
            }

            _roomNextActionTitle.Text = eval.NextActionTitle;
            _roomNextActionTitle.Foreground = eval.AllReady ? AccentGreen : AccentWarn;
            _roomNextActionHint.Text = eval.NextActionHint;
        }

        // =====================================================================
        // FEATURE C: "РЕЖИМ СТРИМЕРА" & SAFE ISSUE REPORT PREVIEW
        // =====================================================================
        private void SetStreamerMode(bool enabled)
        {
            if (_cfg == null) return;
            _cfg.StreamerMode = enabled;
            SaveConfig();
            ApplyStreamerModeUi();
        }

        private void ApplyStreamerModeUi()
        {
            bool sm = _cfg != null && _cfg.StreamerMode;
            if (_btnStreamerFooter != null)
            {
                _btnStreamerFooter.Content = ActionCaption(sm ? L.T("streamer_on") : L.T("streamer_off"));
                _btnStreamerFooter.Background = sm ? AccentCoral : BgInput;
                _btnStreamerFooter.Foreground = sm ? BgSidebar : TextMain;
            }
            if (_chkStreamerSettings != null && _chkStreamerSettings.IsChecked != sm)
                _chkStreamerSettings.IsChecked = sm;

            // Mask footer IP & account display
            if (_sideIp != null)
            {
                string rawIp = !string.IsNullOrEmpty(_activeSidebarIp) ? _activeSidebarIp : _radminIp;
                _sideIp.Text = sm ? "***.***.***.***" : rawIp;
            }
            if (_sideUser != null && _me != null && _me.Ok)
            {
                _sideUser.Text = sm ? "Streamer" : _me.DisplayName;
                if (_sideUserSub != null) _sideUserSub.Text = sm ? "@hidden" : ("@" + _me.Username);
            }

            // Mask sensitive text inputs visually via BlurEffect without corrupting underlying values
            System.Windows.Media.Effects.Effect blur = sm
                ? new System.Windows.Media.Effects.BlurEffect { Radius = 10 }
                : null;
            if (_joinIp != null) _joinIp.Effect = blur;
            if (_hostBind != null) _hostBind.Effect = blur;
            if (_setFork != null) _setFork.Effect = blur;
            if (_setGame != null) _setGame.Effect = blur;
            if (_setLauncherDirBox != null) _setLauncherDirBox.Effect = blur;
            if (_setHub != null) _setHub.Effect = blur;
            if (_vtAddressBox != null) _vtAddressBox.Effect = blur;
            if (_profNickBox != null) _profNickBox.Effect = blur;
            if (_profBioBox != null) _profBioBox.Effect = blur;
            if (_monHostBox != null) _monHostBox.Effect = blur;

            // Update live ping overlay if running
            if (_pingOverlay != null)
            {
                try { _pingOverlay.SetStreamerMode(sm); } catch { }
            }

            // Refresh all cards/panels that display IPs, usernames, recovery codes, or personal paths
            RefreshTailscaleCard();
            RefreshViceTwiceFriends();
            RefreshMyProfileEditor(false);
            UpdateAccountLoggedInfoText();
            if (reloadVideo != null) { try { reloadVideo(); } catch { } }
            RefreshResumeLastSessionCard();
            RefreshFriendsRoomCard();
            UpdateChecklist();
        }

        private void UpdateAccountLoggedInfoText()
        {
            if (_accLoggedInfo == null || _me == null || !_me.Ok) return;
            bool sm = _cfg != null && _cfg.StreamerMode;
            string hubLabel = string.IsNullOrWhiteSpace(_cfg.SocialHubHost)
                ? "Свой хаб (" + StreamerPrivacyService.MaskIp(_radminIp, sm) + ":" + SocialService.DefaultHubPort + ")"
                : StreamerPrivacyService.MaskIp(_cfg.SocialHubHost, sm) + ":" + SocialService.DefaultHubPort;
            _accLoggedInfo.Text =
                "Юзернейм: @" + (sm ? "hidden" : _me.Username) +
                "\nОтображаемое имя: " + (sm ? "Streamer" : _me.DisplayName) +
                "\nКод восстановления: " + (sm ? "••••-••••-••••" : (_me.RecoveryCode ?? "—")) +
                "\nСоциальный хаб: " + hubLabel;
        }

        private UIElement BuildStreamerModeCard()
        {
            var body = new StackPanel();
            _chkStreamerSettings = new CheckBox
            {
                Content = L.T("streamer_toggle") + " — скрывает IP, ник, адрес хоста, пути и оверлей во всех вкладках",
                IsChecked = _cfg != null && _cfg.StreamerMode,
                Margin = new Thickness(0, 0, 0, 8)
            };
            _chkStreamerSettings.Click += (s, e) => SetStreamerMode(_chkStreamerSettings.IsChecked == true);
            body.Children.Add(_chkStreamerSettings);

            _streamerHintText = new TextBlock
            {
                Text = "Никакая телеметрия не собирается. Отчёт о проблеме формируется локально с автоматическим удалением токенов, паролей, IP-адресов и личных путей Windows.",
                Foreground = TextSub,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            };
            body.Children.Add(_streamerHintText);

            var btnPreviewReport = MakeButton(L.T("report_preview"), Primary, 250, 34);
            btnPreviewReport.HorizontalAlignment = HorizontalAlignment.Left;
            btnPreviewReport.Click += (s, e) => ShowSafeIssueReportDialog();
            body.Children.Add(btnPreviewReport);

            return MakeCard(L.T("streamer_toggle") + " и " + L.T("report_preview"), body, "settings");
        }

        private void ShowSafeIssueReportDialog()
        {
            string netLabel = FriendsRoomService.DetectNetworkLabel(!string.IsNullOrEmpty(_activeSidebarIp) ? _activeSidebarIp : _radminIp);
            string targetHost = _joinIp != null ? (_joinIp.Text ?? "").Trim() : (_cfg != null ? _cfg.LastJoinHost : "");
            int targetPort = _cfg != null && _cfg.LastJoinPort > 0 ? _cfg.LastJoinPort : 7777;

            var diag = ConnectionDiagnosticsService.EvaluateTargetHost(
                targetHost, targetPort, true, _lastJoinPingMs, "", _social != null && _social.HubRunning, null);
            string report = StreamerPrivacyService.BuildSafeIssueReport(
                SocialService.AppVersion,
                Environment.OSVersion.VersionString,
                L.T("net_this_pc") + ": " + netLabel + ", " + L.T("net_host_net") + ": " + FriendsRoomService.DetectNetworkLabel(targetHost),
                diag.OverallSummary + " | " + diag.Reason,
                StructuredLogger.GetRecentLines(40));

            var win = new Window
            {
                Title = L.T("report_preview"),
                Width = 700,
                Height = 520,
                Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = BgWindow,
                Foreground = TextMain,
                FontFamily = RoundFont
            };
            var dock = new DockPanel { Margin = new Thickness(16) };
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            var btnCopy = MakeButton(L.T("feature211_46"), Primary, 170, 34);
            btnCopy.Click += (s, e) => { try { Clipboard.SetText(report); } catch { } };
            var btnSave = MakeButton("Сохранить .txt", BgInput, 140, 34);
            btnSave.Margin = new Thickness(8, 0, 0, 0);
            btnSave.Click += (s, e) =>
            {
                var sfd = new Microsoft.Win32.SaveFileDialog { FileName = "vision-safe-report.txt", Filter = "Text|*.txt" };
                if (sfd.ShowDialog() == true)
                {
                    File.WriteAllText(sfd.FileName, report, new UTF8Encoding(false));
                }
            };
            var btnClose = MakeButton("Закрыть", BgInput, 100, 34);
            btnClose.Margin = new Thickness(8, 0, 0, 0);
            btnClose.Click += (s, e) => win.Close();
            btns.Children.Add(btnCopy);
            btns.Children.Add(btnSave);
            btns.Children.Add(btnClose);
            DockPanel.SetDock(btns, Dock.Bottom);
            dock.Children.Add(btns);

            var tb = new TextBox
            {
                Text = report,
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = BgInput,
                Foreground = TextMain,
                BorderBrush = BorderCol,
                Padding = new Thickness(10),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12
            };
            dock.Children.Add(tb);
            win.Content = dock;
            LiquidGlassEngine.ApplyGlassDialogReveal(win, dock);
            ShareGlass(win);
            win.ShowDialog();
        }

        // =====================================================================
        // FEATURE D: "ЦЕНТР ВОССТАНОВЛЕНИЯ" (UNIFIED RECOVERY CENTER)
        // =====================================================================
        private UIElement BuildRecoveryCenterCard()
        {
            var body = new StackPanel();
            body.Children.Add(new TextBlock
            {
                Text = L.T("recovery_sub"),
                Foreground = TextSub,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            });

            var actionsRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            var btnRefresh = MakeButton("↻ Обновить центр", BgInput, 155, 32);
            btnRefresh.Margin = new Thickness(0, 0, 8, 6);
            btnRefresh.Click += (s, e) => RefreshRecoveryCenter();

            var btnProtBackup = MakeButton("Защищённый снимок сейва", Primary, 215, 32);
            btnProtBackup.Margin = new Thickness(0, 0, 8, 6);
            btnProtBackup.Click += (s, e) =>
            {
                try
                {
                    var snap = SafeSaveManager.CreateCoopSnapshotSafe(_dataDir, "manual", true, null);
                    _recoveryStatusText.Foreground = snap != null ? AccentGreen : AccentWarn;
                    _recoveryStatusText.Text = snap != null
                        ? ("Создан защищённый снимок: " + snap.Name + " (" + snap.FileCount + " файлов)")
                        : "Нет активных кооп-сохранений для резервного копирования.";
                    RefreshRecoveryCenter();
                }
                catch (Exception ex)
                {
                    _recoveryStatusText.Foreground = AccentCoral;
                    _recoveryStatusText.Text = "Ошибка создания снимка: " + ex.Message;
                }
            };

            var btnRestoreCfg = _restoreConfigButton = MakeButton("Восстановить конфиг (.bak)", BgInput, 210, 32);
            btnRestoreCfg.Margin = new Thickness(0, 0, 8, 6);
            btnRestoreCfg.Click += (s, e) =>
            {
                if(!CanAdmin)return;
                if (_cfgStore == null || !_cfgStore.IsValidConfigFile(_cfgStore.BackupPath))
                {
                    _recoveryStatusText.Foreground = AccentWarn;
                    _recoveryStatusText.Text = "Резервная копия конфигурации (.bak) не найдена.";
                    return;
                }
                var confirm = MessageBox.Show("Восстановить настройки лаунчера из последней рабочей резервной копии (.bak)?",
                    L.T("recovery_title"), MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm != MessageBoxResult.Yes) return;
                if(!CanAdmin)return;
                var restored = _cfgStore.RestoreFromBackup();
                if (restored.LoadedFromPrimary)
                {
                    var previous=_cfg;
                    _cfg = restored.Config;
                    _cfg.SavedUsername=previous.SavedUsername;
                    _cfg.SavedPassword=previous.SavedPassword;
                    _cfg.SocialHubHost=previous.SocialHubHost;
                    _cfg.AdminModeDisabled=previous.AdminModeDisabled;
                    GlassPreferences.Current=_cfg.Glass=_cfg.Glass??new GlassPreferences();
                    SaveConfig();
                    _recoveryStatusText.Foreground = AccentGreen;
                    _recoveryStatusText.Text = "Конфигурация восстановлена из резервной копии.";
                    Redraw211();
                }
                else
                {
                    _recoveryStatusText.Foreground = AccentCoral;
                    _recoveryStatusText.Text = "Ошибка восстановления конфигурации: " + restored.Error;
                }
            };

            actionsRow.Children.Add(btnRefresh);
            actionsRow.Children.Add(btnProtBackup);
            actionsRow.Children.Add(btnRestoreCfg);
            body.Children.Add(actionsRow);

            _recoveryStatusText = new TextBlock { Text = "", Foreground = TextSub, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
            body.Children.Add(_recoveryStatusText);

            body.Children.Add(new TextBlock { Text = "Снимки кооп-сохранений (с проверкой целостности и предпросмотром):", Foreground = Primary, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 6) });
            _recoverySnapsPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            body.Children.Add(_recoverySnapsPanel);

            body.Children.Add(new TextBlock { Text = "Резервные копии версий лаунчера:", Foreground = Primary, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 6) });
            _recoveryBackupsPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            body.Children.Add(_recoveryBackupsPanel);

            body.Children.Add(new TextBlock { Text = "Диагностика соединения (3 раздельных статуса):", Foreground = Primary, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 6) });
            _recoveryDiagPanel = new StackPanel();
            body.Children.Add(_recoveryDiagPanel);

            RefreshRecoveryCenter();
            return MakeCard(L.T("recovery_title"), body, "checklist");
        }

        private void RefreshRecoveryCenter()
        {
            if (_recoverySnapsPanel == null || _recoveryBackupsPanel == null || _recoveryDiagPanel == null) return;

            // 1. Save snapshots
            _recoverySnapsPanel.Children.Clear();
            var snaps = SafeSaveManager.ListAndInspectSnapshots(_dataDir);
            if (snaps.Count == 0)
            {
                _recoverySnapsPanel.Children.Add(new TextBlock { Text = "Снимков сохранений пока нет.", Foreground = TextMuted, FontSize = 12 });
            }
            else
            {
                foreach (var snap in snaps)
                {
                    var captured = snap;
                    var row = new Border
                    {
                        Background = BgSidebar,
                        BorderBrush = captured.IntegrityOk ? BorderCol : AccentCoral,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(10, 7, 10, 7),
                        Margin = new Thickness(0, 0, 0, 6)
                    };
                    var dock = new DockPanel();
                    var btnRestore = MakeButton("Проверить и восстановить", BgInput, 195, 30);
                    btnRestore.IsEnabled = captured.IntegrityOk;
                    btnRestore.Click += (s, e) => ConfirmAndRestoreSnapshot(captured);
                    DockPanel.SetDock(btnRestore, Dock.Right);
                    dock.Children.Add(btnRestore);

                    var info = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
                    info.Children.Add(new TextBlock
                    {
                        Text = captured.Name + (captured.IsProtected ? "  [ЗАЩИЩЁН]" : ("  [" + captured.SnapshotType + "]")),
                        Foreground = TextMain,
                        FontSize = 12.5,
                        FontWeight = FontWeights.SemiBold
                    });
                    info.Children.Add(new TextBlock
                    {
                        Text = string.Format(CultureInfo.InvariantCulture, "{0}  ·  {1} файлов  ·  {2:0.0} КБ  ·  {3}",
                            captured.CreatedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture),
                            captured.FileCount,
                            captured.TotalBytes / 1024.0,
                            captured.IntegrityMessage),
                        Foreground = captured.IntegrityOk ? AccentGreen : AccentCoral,
                        FontSize = 11.5
                    });
                    dock.Children.Add(info);
                    row.Child = dock;
                    _recoverySnapsPanel.Children.Add(row);
                }
            }

            // 2. Version backups
            _recoveryBackupsPanel.Children.Clear();
            var baks = UpdateHistoryManager.LoadBackups(_dataDir);
            if (baks.Count == 0)
            {
                _recoveryBackupsPanel.Children.Add(new TextBlock { Text = L.T("upd_bak_none"), Foreground = TextMuted, FontSize = 12 });
            }
            else
            {
                foreach (var b in baks)
                {
                    string full = Path.Combine(UpdateHistoryManager.GetBackupsDir(_dataDir), b.FileName);
                    bool valid = UpdateHistoryManager.IsValidPeExecutable(full);
                    _recoveryBackupsPanel.Children.Add(new TextBlock
                    {
                        Text = string.Format(CultureInfo.InvariantCulture, "• v{0}  ·  {1:0.0} МБ  ·  {2}  ·  {3}",
                            b.Version, b.SizeBytes / 1048576.0, b.SavedUtc, valid ? "PE OK" : "Повреждён"),
                        Foreground = valid ? TextSub : AccentCoral,
                        FontSize = 12,
                        Margin = new Thickness(0, 0, 0, 3)
                    });
                }
            }

            // 3. Honest 3-stage connection diagnostics
            _recoveryDiagPanel.Children.Clear();
            string host = _joinIp != null ? (_joinIp.Text ?? "").Trim() : (_cfg != null ? _cfg.LastJoinHost : "");
            int port = _cfg != null && _cfg.LastJoinPort > 0 ? _cfg.LastJoinPort : 7777;
            bool sm = _cfg != null && _cfg.StreamerMode;
            var rep = ConnectionDiagnosticsService.EvaluateTargetHost(host, port, true, _lastJoinPingMs, "", _social != null && _social.HubRunning, null);

            Action<string, DiagnosticStatus, string> addDiagRow = (lbl, st, val) =>
            {
                Brush col = st == DiagnosticStatus.Ok ? AccentGreen : (st == DiagnosticStatus.Error ? AccentCoral : (st == DiagnosticStatus.Warning ? AccentWarn : TextSub));
                _recoveryDiagPanel.Children.Add(new TextBlock
                {
                    Text = lbl + ": " + StreamerPrivacyService.MaskIp(val, sm),
                    Foreground = col,
                    FontSize = 12,
                    Margin = new Thickness(0, 0, 0, 3),
                    TextWrapping = TextWrapping.Wrap
                });
            };
            addDiagRow("1. " + L.T("diag_host_ok"), rep.HostReachable, rep.HostSummary);
            addDiagRow("2. " + L.T("diag_svc_ok"), rep.ServiceResponding, rep.ServiceSummary);
            addDiagRow("3. " + L.T("diag_game_confirmed"), rep.GameConnectionConfirmed, rep.GameSummary);
        }

        private void ConfirmAndRestoreSnapshot(SnapshotInspectionResult snap)
        {
            string preview = snap.PreviewFiles.Count > 0
                ? string.Join("\n  • ", snap.PreviewFiles.Take(15).ToArray())
                : "(нет файлов)";
            string msg = string.Format(CultureInfo.InvariantCulture,
                "Восстановить снимок «{0}»?\n\nФайлов: {1} ({2:0.0} КБ)\nЦелостность: {3}\n\nБудут восстановлены:\n  • {4}\n\nПеред заменой автоматически создаётся защищённая резервная копия текущих сохранений.",
                snap.Name, snap.FileCount, snap.TotalBytes / 1024.0, snap.IntegrityMessage, preview);

            if (MessageBox.Show(msg, L.T("recovery_title"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            var res = SafeSaveManager.RestoreCoopSnapshotSafe(_dataDir, snap.FullPath);
            if (res.Ok)
            {
                _recoveryStatusText.Foreground = AccentGreen;
                _recoveryStatusText.Text = string.Format(CultureInfo.InvariantCulture,
                    "Восстановлено файлов: {0}. Создан защищённый снимок: {1}",
                    res.FilesRestored, string.IsNullOrEmpty(res.PreRestoreBackupPath) ? "—" : Path.GetFileName(res.PreRestoreBackupPath));
            }
            else
            {
                _recoveryStatusText.Foreground = AccentCoral;
                _recoveryStatusText.Text = "Ошибка восстановления: " + res.Error + (res.RolledBack ? " (выполнен полный откат)" : "");
            }
            RefreshRecoveryCenter();
        }

        // =====================================================================
        // FEATURE E: "ПРИВАТНОСТЬ ПРОФИЛЯ" (PROFILE PRIVACY CONTROLS)
        // =====================================================================
        private UIElement BuildProfilePrivacyCard()
        {
            var body = new StackPanel();
            body.Children.Add(new TextBlock
            {
                Text = "Выберите видимость профиля. В локальном режиме аватар, баннер и данные профиля никогда не отправляются во внешние сервисы.",
                Foreground = TextSub,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            });

            bool isPublic = _cfg != null && string.Equals(_cfg.ProfileVisibility, "public", StringComparison.OrdinalIgnoreCase);
            _rbProfileLocal = new RadioButton { GroupName = "VisionProfileVis", Content = L.T("privacy_local"), IsChecked = !isPublic, Foreground = TextMain, Margin = new Thickness(0, 0, 0, 6) };
            _rbProfilePublic = new RadioButton { GroupName = "VisionProfileVis", Content = L.T("privacy_public"), IsChecked = isPublic, Foreground = TextMain, Margin = new Thickness(0, 0, 0, 8) };
            _chkExternalCdnConsent = new CheckBox
            {
                Content = L.T("privacy_cdn_consent"),
                IsChecked = _cfg != null && _cfg.ExternalImageUploadConsent,
                IsEnabled = isPublic,
                Margin = new Thickness(18, 0, 0, 8)
            };
            _privacyStatusText = new TextBlock { Text = "", Foreground = AccentGreen, FontSize = 11.5, TextWrapping = TextWrapping.Wrap };

            Action applyPrivacy = () =>
            {
                bool pub = _rbProfilePublic.IsChecked == true;
                _chkExternalCdnConsent.IsEnabled = pub;
                if (!pub) _chkExternalCdnConsent.IsChecked = false;
                _cfg.ProfileVisibility = pub ? "public" : "local";
                _cfg.ExternalImageUploadConsent = pub && _chkExternalCdnConsent.IsChecked == true;
                SyncPrivacyToSocialService();
                SaveConfig();
                _privacyStatusText.Text = pub
                    ? (_cfg.ExternalImageUploadConsent
                        ? "Публичный профиль включён; загрузка аватара/баннера на внешний хостинг разрешена."
                        : "Публичный профиль включён (текст); аватар и баннер остаются локальными.")
                    : "Локальный режим: данные профиля и изображения хранятся только локально.";
            };

            _rbProfileLocal.Click += (s, e) => applyPrivacy();
            _rbProfilePublic.Click += (s, e) => applyPrivacy();
            _chkExternalCdnConsent.Click += (s, e) =>
            {
                if (_chkExternalCdnConsent.IsChecked == true)
                {
                    var ans = MessageBox.Show(
                        "При загрузке аватара или баннера изображение будет отправлено на внешний публичный сервис (freeimage.host) и станет доступно по ссылке.\n\nВы подтверждаете согласие?",
                        L.T("privacy_title"), MessageBoxButton.YesNo, MessageBoxImage.Information);
                    if (ans != MessageBoxResult.Yes)
                    {
                        _chkExternalCdnConsent.IsChecked = false;
                        return;
                    }
                }
                applyPrivacy();
            };

            body.Children.Add(_rbProfileLocal);
            body.Children.Add(_rbProfilePublic);
            body.Children.Add(_chkExternalCdnConsent);
            body.Children.Add(_privacyStatusText);
            return MakeCard(L.T("privacy_title"), body, "account");
        }
    }
}
