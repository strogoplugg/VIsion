using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace ReVIvedRadmin
{
    public partial class MainWindow
    {
        private Grid _tutorialHost;
        private Border _tutorialOverlay;
        private bool _tutorialAutoTriggered;

        private sealed class TutorialStepInfo
        {
            public string IconKey;
            public string Badge;
            public string Title;
            public string Subtitle;
            public string[] Bullets;
            public string Tip;
            public int TargetPage;
        }

        private bool IsHeadlessTestEnvironment()
        {
            try
            {
                if (Left < -5000 || Top < -5000) return true;
                string envDir = Environment.GetEnvironmentVariable("VISION_DATA_DIR") ?? "";
                if (envDir.IndexOf("vision-v5-tab-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    envDir.IndexOf("VisionGlass-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    envDir.IndexOf("VisionHeader-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    envDir.IndexOf("live_audit", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            catch { }
            return false;
        }

        private void MaybeShowOnboardingTutorial()
        {
            if (_tutorialAutoTriggered || IsHeadlessTestEnvironment()) return;
            _tutorialAutoTriggered = true;

            string seen = _cfg != null ? (_cfg.LastTutorialVersion ?? "").Trim() : "";
            string current = SocialService.AppVersion ?? "";
            bool isBrandNew = string.IsNullOrEmpty(seen);
            bool isNewVersion = !string.Equals(seen, current, StringComparison.OrdinalIgnoreCase);

            if (!isBrandNew && !isNewVersion) return;

            var delay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(_cfg != null && _cfg.SkipIntro ? 350 : 1200) };
            delay.Tick += (s, e) =>
            {
                delay.Stop();
                if (!IsLoaded || !IsVisible) return;
                ShowOnboardingTutorial(true, isBrandNew);
            };
            delay.Start();
        }

        private List<TutorialStepInfo> BuildTutorialSteps(bool isBrandNew)
        {
            string latestSummary = "";
            try
            {
                var notes = UpdateHistoryManager.GetBuiltInChangelog();
                if (notes != null && notes.Count > 0)
                    latestSummary = notes[0].Summary;
            }
            catch { }

            string whatsNewLine = string.IsNullOrWhiteSpace(latestSummary)
                ? GT("Версия " + SocialService.AppVersion + ": обновлённый дизайн, стабильность и новые функции.",
                     "Version " + SocialService.AppVersion + ": refreshed design, stability & new features.",
                     "Версія " + SocialService.AppVersion + ": оновлений дизайн, стабільність та нові функції.")
                : (GT("Новое в v", "New in v", "Нове у v") + SocialService.AppVersion + ": " + latestSummary);

            return new List<TutorialStepInfo>
            {
                new TutorialStepInfo
                {
                    IconKey = "play",
                    Badge = isBrandNew ? GT("ДОБРО ПОЖАЛОВАТЬ", "WELCOME", "ЛАСКАВО ПРОСИМО") : (GT("ОБНОВЛЕНИЕ v", "UPDATE v", "ОНОВЛЕННЯ v") + SocialService.AppVersion),
                    Title = GT("Добро пожаловать в VIsion Launcher", "Welcome to VIsion Launcher", "Ласкаво просимо до VIsion Launcher"),
                    Subtitle = GT("Краткий гид по всем разделам лаунчера — займёт меньше минуты.",
                                  "A quick walkthrough of every section in the launcher — takes under a minute.",
                                  "Короткий гід по всіх розділах лаунчера — займе менше хвилини."),
                    Bullets = new[]
                    {
                        whatsNewLine,
                        GT("Все разделы доступны в меню навигации (слева или снизу) и по горячим клавишам Ctrl+1 … Ctrl+8.",
                           "All sections are available in the navigation bar (left or bottom) and via hotkeys Ctrl+1 … Ctrl+8.",
                           "Усі розділи доступні в меню навігації (зліва або знизу) та за гарячими клавішами Ctrl+1 … Ctrl+8."),
                        GT("Наведите курсор на любую вкладку или настройку — всплывающая подсказка объяснит, за что она отвечает.",
                           "Hover over any tab or setting — a tooltip immediately explains what it does.",
                           "Наведіть курсор на будь-яку вкладку або налаштування — підказка одразу пояснить, за що воно відповідає."),
                        GT("Открыть эту инструкцию повторно можно в любой момент кнопкой «?» в шапке окна или клавишей F1.",
                           "You can reopen this guide anytime via the '?' button in the top bar or by pressing F1.",
                           "Відкрити цю інструкцію повторно можна будь-коли кнопкою «?» у шапці вікна або клавішею F1.")
                    },
                    Tip = GT("Совет: нажмите «Далее →», чтобы пройтись по всем вкладкам, или выберите нужный шаг сверху.",
                             "Tip: click 'Next →' to walk through every tab, or click any step pill at the top.",
                             "Порада: натисніть «Далі →», щоб пройтися по всіх вкладках, або оберіть потрібний крок зверху."),
                    TargetPage = -1
                },
                new TutorialStepInfo
                {
                    IconKey = "play",
                    Badge = GT("ВКЛАДКА 1 · CTRL+1", "TAB 1 · CTRL+1", "ВКЛАДКА 1 · CTRL+1"),
                    Title = GT("Играть — запуск, форки и графика", "Play — Launch, Forks & Graphics", "Грати — запуск, форки та графіка"),
                    Subtitle = GT("Главный экран для запуска GTA VI в одиночном или сетевом режиме.",
                                  "Main screen to launch GTA VI in solo or multiplayer mode.",
                                  "Головний екран для запуску GTA VI в одиночному або мережевому режимі."),
                    Bullets = new[]
                    {
                        GT("Выбор форка: укажите папку игры (VODKA Continued, VIctory, Larpcity и др.) или нажмите «Найти» для автопоиска.",
                           "Fork selection: pick your game folder (VODKA Continued, VIctory, Larpcity, etc.) or click 'Find' to auto-detect.",
                           "Вибір форку: вкажіть папку гри (VODKA Continued, VIctory, Larpcity тощо) або натисніть «Знайти» для автопошуку."),
                        GT("Параметры графики: понятные блоки (Экран, DLSS/FSR/FG, Качество мира, HDR) и ползунки плотности трафика/толпы.",
                           "Graphics Settings: clear grouped cards (Display, DLSS/FSR/FG, World Quality, HDR) plus traffic/crowd sliders.",
                           "Параметри графіки: зрозумілі блоки (Екран, DLSS/FSR/FG, Якість світу, HDR) та повзунки щільності трафіку/натовпу."),
                        GT("Чек-лист «Перед стартом»: показывает готовность сети и игры; карточка «Продолжить прошлую сессию» возвращает на последний сервер.",
                           "Preflight checklist: shows network & game readiness; 'Resume Last Session' returns you to your last server.",
                           "Чек-лист «Перед стартом»: показує готовність мережі та гри; картка «Продовжити минулу сесію» повертає на останній сервер.")
                    },
                    Tip = GT("Совет: введите адрес хоста (Radmin VPN или Tailscale) и нажмите «Играть» — лаунчер сам подтянет нужные рантаймы.",
                             "Tip: enter the host address (Radmin VPN or Tailscale) and press Play — the launcher syncs required runtimes automatically.",
                             "Порада: введіть адресу хоста (Radmin VPN або Tailscale) і натисніть «Грати» — лаунчер сам підтягне потрібні рантайми."),
                    TargetPage = 0
                },
                new TutorialStepInfo
                {
                    IconKey = "coop",
                    Badge = GT("ВКЛАДКА 2 · CTRL+2", "TAB 2 · CTRL+2", "ВКЛАДКА 2 · CTRL+2"),
                    Title = GT("Играть вдвоём — ViceTwice и Split Screen", "Co-op — ViceTwice & Split Screen", "Грати вдвох — ViceTwice та Split Screen"),
                    Subtitle = GT("Совместная игра с другом по сети или на одном компьютере.",
                                  "Play together with a friend over the network or on one PC.",
                                  "Спільна гра з другом по мережі або на одному комп'ютері."),
                    Bullets = new[]
                    {
                        GT("ViceTwice: встроенная автопроверка и обновление ASI-плагина в 1 клик, выбор роли «Хост» или «Клиент».",
                           "ViceTwice: built-in 1-click ASI plugin auto-update, plus Host or Client role selection.",
                           "ViceTwice: вбудована автоперевірка й оновлення ASI-плагіна в 1 клік, вибір ролі «Хост» або «Клієнт»."),
                        GT("Настройки кооператива: дружественный огонь, синхронизация дверей, транспорта и мира.",
                           "Co-op options: friendly fire, door sync, car follow, and world sync toggles.",
                           "Налаштування кооперативу: дружній вогонь, синхронізація дверей, транспорту та світу."),
                        GT("Split Screen: безопасные снимки сохранений с проверкой SHA-256 и автоматическим откатом при сбоях.",
                           "Split Screen: safe save snapshots with SHA-256 verification and automatic rollback on errors.",
                           "Split Screen: безпечні знімки збережень із перевіркою SHA-256 та автоматичним відкатом при збоях.")
                    },
                    Tip = GT("Совет: перед игрой через ViceTwice просто откройте вкладку — лаунчер сам проверит наличие свежей версии плагина.",
                             "Tip: just open the Co-op tab before playing — the launcher automatically checks for the latest ViceTwice release.",
                             "Порада: перед грою через ViceTwice просто відкрийте вкладку — лаунчер сам перевірить наявність свіжої версії плагіна."),
                    TargetPage = 1
                },
                new TutorialStepInfo
                {
                    IconKey = "host",
                    Badge = GT("ВКЛАДКА 3 · CTRL+3", "TAB 3 · CTRL+3", "ВКЛАДКА 3 · CTRL+3"),
                    Title = GT("Хост — свой приватный сервер", "Host — Your Private Server", "Хост — власний приватний сервер"),
                    Subtitle = GT("Поднимите комнату для друзей без сложной настройки портов.",
                                  "Start a private room for friends without complex port forwarding.",
                                  "Підніміть кімнату для друзів без складного налаштування портів."),
                    Bullets = new[]
                    {
                        GT("Лаунчер автоматически определяет ваши локальные адреса Radmin VPN (26.x.x.x) и Tailscale (100.x.x.x).",
                           "Automatically detects your Radmin VPN (26.x.x.x) and Tailscale (100.x.x.x) addresses.",
                           "Лаунчер автоматично визначає ваші локальні адреси Radmin VPN (26.x.x.x) та Tailscale (100.x.x.x)."),
                        GT("Кнопка «Запустить хост» стартует сервер, открывает статус и позволяет пригласить друзей одной кнопкой.",
                           "'Start Host' launches the server, shows live status, and lets you invite friends in one click.",
                           "Кнопка «Запустити хост» стартує сервер, показує статус і дозволяє запросити друзів однією кнопкою."),
                        GT("Кнопка «Подключиться к себе» сразу запускает игру с подключением к вашему серверу.",
                           "'Join Own Server' immediately launches the game connected to your local host.",
                           "Кнопка «Підключитися до себе» одразу запускає гру з підключенням до вашого сервера.")
                    },
                    Tip = GT("Совет: если включён Режим стримера, ваш IP-адрес хоста будет автоматически скрыт на экране.",
                             "Tip: when Streamer Mode is enabled, your host IP address is automatically masked on screen.",
                             "Порада: якщо увімкнено Режим стрімера, вашу IP-адресу хоста буде автоматично приховано на екрані."),
                    TargetPage = 2
                },
                new TutorialStepInfo
                {
                    IconKey = "mods",
                    Badge = GT("ВКЛАДКА 4 · CTRL+4", "TAB 4 · CTRL+4", "ВКЛАДКА 4 · CTRL+4"),
                    Title = GT("Моды — браузер, установка и перенос", "Mods — Browser, Install & Transfer", "Моди — браузер, встановлення та перенесення"),
                    Subtitle = GT("Управляйте модами (.dll) и плагинами (.asi) без ручной распаковки архивов.",
                                  "Manage mods (.dll) and plugins (.asi) without manually unpacking archives.",
                                  "Керуйте модами (.dll) та плагінами (.asi) без ручного розпакування архівів."),
                    Bullets = new[]
                    {
                        GT("Браузер модов PortWatch: установка в 1 клик — .dll идут сразу в mods/, .asi в plugins/, .luau в scripts/.",
                           "PortWatch Mod Browser: 1-click install — .dll goes straight to mods/, .asi to plugins/, .luau to scripts/.",
                           "Браузер модів PortWatch: встановлення в 1 клік — .dll йдуть одразу в mods/, .asi в plugins/, .luau в scripts/."),
                        GT("Установленные моды помечаются «✓ Установлено», а рядом появляется кнопка «Удалить» для полной очистки всех файлов мода.",
                           "Installed mods show '✓ Installed' alongside a 'Delete' button that cleanly removes all mod files.",
                           "Встановлені моди позначаються «✓ Встановлено», а поруч з'являється кнопка «Видалити» для повного очищення."),
                        GT("Собственные папки и перенос: можно указать свои папки модов/плагинов и перенести файлы между форками кнопкой «⇄ Перенести моды».",
                           "Custom folders & transfer: set custom mods/plugins folders and move files between forks with '⇄ Transfer Mods'.",
                           "Власні папки та перенесення: можна вказати свої папки модів/плагінів і перенести файли між форками кнопкою «⇄ Перенести моди».")
                    },
                    Tip = GT("Совет: любой установленный мод можно временно выключить переключателем, не удаляя файл с диска.",
                             "Tip: you can temporarily disable any installed mod with its toggle without deleting it from disk.",
                             "Порада: будь-який встановлений мод можна тимчасово вимкнути перемикачем, не видаляючи файл із диска."),
                    TargetPage = 3
                },
                new TutorialStepInfo
                {
                    IconKey = "friends",
                    Badge = GT("ВКЛАДКИ 5, 6 И 8 · CTRL+5 / 6 / 8", "TABS 5, 6 & 8 · CTRL+5 / 6 / 8", "ВКЛАДКИ 5, 6 ТА 8 · CTRL+5 / 6 / 8"),
                    Title = GT("Друзья, Аккаунт и VISION Monitor", "Friends, Account & VISION Monitor", "Друзі, Акаунт та VISION Monitor"),
                    Subtitle = GT("Общение, приватность профиля и реальная диагностика ПК и сети.",
                                  "Social room, profile privacy, and real-time PC & network diagnostics.",
                                  "Спілкування, приватність профілю та реальна діагностика ПК і мережі."),
                    Bullets = new[]
                    {
                        GT("Друзья (Ctrl+5): «Комната друзей» показывает готовность участников и версии, рядом — чат и приглашения.",
                           "Friends (Ctrl+5): 'Friends Room' displays participant readiness & versions alongside chat and invites.",
                           "Друзі (Ctrl+5): «Кімната друзів» показує готовність учасників і версії, поруч — чат і запрошення."),
                        GT("Аккаунт (Ctrl+6): выбор локального или публичного профиля, тема карточки и Режим стримера (скрывает IP, ник и пути).",
                           "Account (Ctrl+6): local or public profile choice, card theme, and Streamer Mode (masks IPs, username & paths).",
                           "Акаунт (Ctrl+6): вибір локального чи публічного профілю, тема картки та Режим стрімера (приховує IP, нік і шляхи)."),
                        GT("VISION Monitor (Ctrl+8): честные графики RTT-пинга, потерь пакетов, джиттера, CPU, GPU, RAM, VRAM и оверлей поверх игры.",
                           "VISION Monitor (Ctrl+8): real-time RTT ping, packet loss, jitter, CPU, GPU, RAM, VRAM graphs & in-game overlay.",
                           "VISION Monitor (Ctrl+8): чесні графіки RTT-пінгу, втрат пакетів, джиттера, CPU, GPU, RAM, VRAM та оверлей поверх гри.")
                    },
                    Tip = GT("Совет: VISION Monitor не нагружает систему в простое — измерения запускаются только когда вы сами их включите.",
                             "Tip: VISION Monitor uses zero resources when idle — polling only runs when you turn it on.",
                             "Порада: VISION Monitor не навантажує систему в простої — вимірювання запускаються лише коли ви самі їх увімкнете."),
                    TargetPage = 4
                },
                new TutorialStepInfo
                {
                    IconKey = "settings",
                    Badge = GT("ВКЛАДКА 7 · CTRL+7", "TAB 7 · CTRL+7", "ВКЛАДКА 7 · CTRL+7"),
                    Title = GT("Настройки, темы и Центр восстановления", "Settings, Themes & Recovery Center", "Налаштування, теми та Центр відновлення"),
                    Subtitle = GT("Персонализация лаунчера, обновления и защита ваших данных.",
                                  "Customize the launcher, update safely, and protect your data.",
                                  "Персоналізація лаунчера, оновлення та захист ваших даних."),
                    Bullets = new[]
                    {
                        GT("Внешний вид: 7 тем оформления, расположение меню (слева или снизу), снег, гирлянда, новогодние шапки и облегчённый режим эффектов.",
                           "Appearance: 7 themes, sidebar or bottom navigation bar, snow, garland, Santa hats & lightweight effects mode.",
                           "Зовнішній вигляд: 7 тем оформлення, розташування меню (зліва або знизу), сніг, гірлянда, шапки та полегшений режим ефектів."),
                        GT("Обновления: транзакционная загрузка с проверкой SHA-256 каждого файла и безопасным откатом при обрыве связи.",
                           "Updates: transactional downloads with SHA-256 verification on every file and automatic rollback on failure.",
                           "Оновлення: транзакційне завантаження з перевіркою SHA-256 кожного файлу та безпечним відкатом при обриві."),
                        GT("Центр восстановления: бэкапы конфигурации, откат версии, диагностика и предпросмотр безопасного отчёта без личных данных.",
                           "Recovery Center: config backups, version rollback, diagnostics & privacy-redacted issue report preview.",
                           "Центр відновлення: бекапи конфігурації, відкат версії, діагностика та перегляд безпечного звіту без особистих даних.")
                    },
                    Tip = GT("Готово! Если понадобится пересмотреть инструкцию позже — нажмите кнопку «?» в правом верхнем углу или клавишу F1.",
                             "All set! Reopen this guide anytime by clicking '?' in the top-right bar or pressing F1.",
                             "Готово! Якщо знадобиться переглянути інструкцію пізніше — натисніть «?» у правому верхньому куті або клавішу F1."),
                    TargetPage = 6
                }
            };
        }

        private void CloseOnboardingTutorial(bool markSeen)
        {
            if (markSeen && _cfg != null)
            {
                if (!string.Equals(_cfg.LastTutorialVersion, SocialService.AppVersion, StringComparison.OrdinalIgnoreCase))
                {
                    _cfg.LastTutorialVersion = SocialService.AppVersion;
                    SaveConfig();
                }
            }
            if (_tutorialOverlay != null && _tutorialHost != null)
            {
                var ov = _tutorialOverlay;
                _tutorialOverlay = null;
                if (GlassPreferences.Motion)
                {
                    var fade = new DoubleAnimation(ov.Opacity, 0, TimeSpan.FromMilliseconds(160));
                    fade.Completed += (s, e) => { try { _tutorialHost.Children.Remove(ov); } catch { } };
                    ov.BeginAnimation(OpacityProperty, fade);
                }
                else
                {
                    try { _tutorialHost.Children.Remove(ov); } catch { }
                }
            }
        }

        public void ShowOnboardingTutorial(bool isAutoNewVersion, bool isBrandNew = false)
        {
            if (_tutorialHost == null) return;
            if (_tutorialOverlay != null) CloseOnboardingTutorial(false);

            var steps = BuildTutorialSteps(isBrandNew);
            int currentIdx = 0;

            var overlay = _tutorialOverlay = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(208, 6, 8, 12)),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Opacity = 0
            };
            Panel.SetZIndex(overlay, 900);

            var cardBg = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            cardBg.GradientStops.Add(new GradientStop(BlendInk(BgCard, Primary, 0.14), 0.0));
            cardBg.GradientStops.Add(new GradientStop(Ink(BgWindow, 248), 0.55));
            cardBg.GradientStops.Add(new GradientStop(BlendInk(BgSidebar, Primary, 0.08), 1.0));
            cardBg.Freeze();

            var card = new Border
            {
                Width = 760,
                MaxWidth = 820,
                MaxHeight = 600,
                Background = cardBg,
                BorderBrush = new SolidColorBrush(BlendInk(BorderCol, Primary, 0.45)),
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(26, 22, 26, 22),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 38,
                    ShadowDepth = 10,
                    Opacity = 0.65
                }
            };

            var root = new DockPanel { LastChildFill = true };

            // TOP HEADER: Badge + Step counter + Close button
            var topBar = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            var btnClose = new Button
            {
                Content = "✕",
                Width = 34,
                Height = 30,
                Background = BgInput,
                Foreground = TextSub,
                FontSize = 13,
                ToolTip = GT("Закрыть инструкцию (Esc)", "Close guide (Esc)", "Закрити інструкцію (Esc)")
            };
            btnClose.Click += (s, e) => CloseOnboardingTutorial(true);
            DockPanel.SetDock(btnClose, Dock.Right);
            topBar.Children.Add(btnClose);

            var stepCounter = new TextBlock
            {
                Foreground = TextSub,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            DockPanel.SetDock(stepCounter, Dock.Right);
            topBar.Children.Add(stepCounter);

            var badgeBorder = new Border
            {
                Background = new SolidColorBrush(BlendInk(BgInput, Primary, 0.25)),
                BorderBrush = new SolidColorBrush(BlendInk(BorderCol, Primary, 0.5)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 4, 10, 4),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            var badgeText = new TextBlock
            {
                Foreground = Primary,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            };
            badgeBorder.Child = badgeText;
            topBar.Children.Add(badgeBorder);
            DockPanel.SetDock(topBar, Dock.Top);
            root.Children.Add(topBar);

            // STEP PILLS ROW (clickable jump to any step)
            var pillsRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 16) };
            var pillButtons = new List<Button>();
            DockPanel.SetDock(pillsRow, Dock.Top);
            root.Children.Add(pillsRow);

            // BOTTOM FOOTER: Skip + Go To Tab | Back + Next/Finish
            var footer = new DockPanel { Margin = new Thickness(0, 18, 0, 0) };
            var rightBtns = new StackPanel { Orientation = Orientation.Horizontal };
            var btnBack = MakeButton(GT("← Назад", "← Back", "← Назад"), BgInput, 112, 36);
            btnBack.Margin = new Thickness(0, 0, 8, 0);
            var btnNext = MakeButton(GT("Далее →", "Next →", "Далі →"), Primary, 152, 36);
            rightBtns.Children.Add(btnBack);
            rightBtns.Children.Add(btnNext);
            DockPanel.SetDock(rightBtns, Dock.Right);
            footer.Children.Add(rightBtns);

            var leftBtns = new StackPanel { Orientation = Orientation.Horizontal };
            var btnSkip = MakeButton(GT("Пропустить", "Skip", "Пропустити"), BgInput, 122, 36);
            btnSkip.Margin = new Thickness(0, 0, 8, 0);
            btnSkip.Click += (s, e) => CloseOnboardingTutorial(true);
            var btnJump = MakeButton(GT("Открыть вкладку ↗", "Open tab ↗", "Відкрити вкладку ↗"), BgInput, 166, 36);
            leftBtns.Children.Add(btnSkip);
            leftBtns.Children.Add(btnJump);
            footer.Children.Add(leftBtns);
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(footer);

            // CENTER CONTENT
            var bodyScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            var bodyStack = new StackPanel();
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            var iconHolder = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(BlendInk(BgInput, Primary, 0.22)),
                BorderBrush = new SolidColorBrush(BlendInk(BorderCol, Primary, 0.45)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var titleText = new TextBlock
            {
                Foreground = TextMain,
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            titleRow.Children.Add(iconHolder);
            titleRow.Children.Add(titleText);
            bodyStack.Children.Add(titleRow);

            var subtitleText = new TextBlock
            {
                Foreground = TextSub,
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 14)
            };
            bodyStack.Children.Add(subtitleText);

            var bulletsPanel = new StackPanel();
            bodyStack.Children.Add(bulletsPanel);

            var tipBox = new Border
            {
                Background = new SolidColorBrush(BlendInk(BgInput, AccentGreen, 0.12)),
                BorderBrush = new SolidColorBrush(BlendInk(BorderCol, AccentGreen, 0.35)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 10, 0, 0)
            };
            var tipText = new TextBlock
            {
                Foreground = TextMain,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap
            };
            tipBox.Child = tipText;
            bodyStack.Children.Add(tipBox);

            bodyScroll.Content = bodyStack;
            root.Children.Add(bodyScroll);
            card.Child = root;
            overlay.Child = card;

            Action renderStep = null;
            for (int i = 0; i < steps.Count; i++)
            {
                int idx = i;
                var pill = new Button
                {
                    Content = (i + 1).ToString(),
                    Width = 34,
                    Height = 26,
                    FontSize = 11.5,
                    Margin = new Thickness(0, 0, 6, 4),
                    ToolTip = steps[i].Title
                };
                pill.Click += (s, e) => { currentIdx = idx; if (renderStep != null) renderStep(); };
                pillButtons.Add(pill);
                pillsRow.Children.Add(pill);
            }

            renderStep = () =>
            {
                var st = steps[currentIdx];
                badgeText.Text = st.Badge;
                stepCounter.Text = GT("Шаг ", "Step ", "Крок ") + (currentIdx + 1) + " / " + steps.Count;
                iconHolder.Child = MakeVectorIcon(st.IconKey, 18, Primary);
                titleText.Text = st.Title;
                subtitleText.Text = st.Subtitle;

                bulletsPanel.Children.Clear();
                foreach (string b in st.Bullets)
                {
                    var row = new Border
                    {
                        Background = new SolidColorBrush(Ink(BgInput, 195)),
                        BorderBrush = BorderCol,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(10),
                        Padding = new Thickness(12, 9, 12, 9),
                        Margin = new Thickness(0, 0, 0, 8)
                    };
                    var dp = new DockPanel();
                    var dot = new Border
                    {
                        Width = 7,
                        Height = 7,
                        CornerRadius = new CornerRadius(3.5),
                        Background = Primary,
                        VerticalAlignment = VerticalAlignment.Top,
                        Margin = new Thickness(0, 5, 10, 0)
                    };
                    DockPanel.SetDock(dot, Dock.Left);
                    dp.Children.Add(dot);
                    dp.Children.Add(new TextBlock
                    {
                        Text = b,
                        Foreground = TextMain,
                        FontSize = 12.8,
                        TextWrapping = TextWrapping.Wrap
                    });
                    row.Child = dp;
                    bulletsPanel.Children.Add(row);
                }

                tipText.Text = st.Tip;

                for (int i = 0; i < pillButtons.Count; i++)
                {
                    bool active = i == currentIdx;
                    pillButtons[i].Background = active ? Primary : BgInput;
                    pillButtons[i].Foreground = active ? Brushes.White : TextSub;
                    pillButtons[i].FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
                }

                btnBack.IsEnabled = currentIdx > 0;
                btnJump.Visibility = st.TargetPage >= 0 ? Visibility.Visible : Visibility.Collapsed;
                bool isLast = currentIdx == steps.Count - 1;
                btnNext.Content = ActionCaption(isLast
                    ? GT("✓ Готово, начать!", "✓ Done, let's go!", "✓ Готово, почати!")
                    : GT("Далее →", "Next →", "Далі →"));
                bodyScroll.ScrollToTop();
            };

            btnBack.Click += (s, e) => { if (currentIdx > 0) { currentIdx--; renderStep(); } };
            btnNext.Click += (s, e) =>
            {
                if (currentIdx < steps.Count - 1) { currentIdx++; renderStep(); }
                else CloseOnboardingTutorial(true);
            };
            btnJump.Click += (s, e) =>
            {
                int tp = steps[currentIdx].TargetPage;
                CloseOnboardingTutorial(true);
                if (tp >= 0 && tp < _navButtons.Count) SelectPage(tp);
            };

            overlay.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { CloseOnboardingTutorial(true); e.Handled = true; }
                else if (e.Key == Key.Right && currentIdx < steps.Count - 1) { currentIdx++; renderStep(); e.Handled = true; }
                else if (e.Key == Key.Left && currentIdx > 0) { currentIdx--; renderStep(); e.Handled = true; }
            };

            renderStep();
            _tutorialHost.Children.Add(overlay);
            if (GlassPreferences.Motion)
                overlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
            else
                overlay.Opacity = 1;
        }
    }
}
