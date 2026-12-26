<p align="center">
  <img src="assets/vice-sunset.jpg" alt="VIsion Launcher Banner" width="100%" />
</p>

<h1 align="center">
  <img src="assets/revi-icon.png" alt="VIsion Icon" width="38" valign="middle" />
  &nbsp;VIsion Launcher
</h1>

<p align="center">
  <b>Универсальный лаунчер для мультиплеера, кооператива и модов GTA VI · ZexM Obsidian + Apple Liquid Glass v5 · 120 FPS + Rust Core</b>
</p>

<p align="center">
  <a href="https://github.com/strogoplugg/VIsion/releases/latest/download/VIsion-Setup.exe">
    <img src="https://img.shields.io/badge/Скачать-VIsion%20Setup-FF4769?style=for-the-badge&logo=windows" alt="Download VIsion Setup" />
  </a>
  <a href="https://github.com/strogoplugg/VIsion/releases/latest">
    <img src="https://img.shields.io/github/v/release/strogoplugg/VIsion?style=for-the-badge&label=%D0%92%D0%B5%D1%80%D1%81%D0%B8%D1%8F&color=38bdf8" alt="Latest Version" />
  </a>
  <a href="https://github.com/strogoplugg/VIsion/releases">
    <img src="https://img.shields.io/github/downloads/strogoplugg/VIsion/total?style=for-the-badge&label=Downloads&color=3BE8B0" alt="Total Downloads" />
  </a>
  <img src="https://img.shields.io/badge/Платформа-Windows%2010%2F11%20x64-141925?style=for-the-badge" alt="Windows x64" />
</p>

---

## Что нового в v5.2.9 (Launcher Edition)

- **Защита списков в настройках графики** — выпадающие списки в «Параметрах графики» переведены в чистый режим выбора без возможности случайно стереть текст.

- **Адаптивный цвет кнопки меню «•••»** — стеклянная кнопка и раскрывающееся меню Liquid Glass в правом нижнем углу теперь автоматически подстраиваются под палитру выбранной темы лаунчера.

- **Прямая распаковка модов и выбор папки плагинов** — при установке из браузера модов .dll сразу распаковываются в mods/, .asi — в plugins/, .luau — в scripts/; во вкладке «Моды» добавлен отдельный ручной выбор папки плагинов (.asi).

- **Интуитивные настройки графики** — параметры разбиты на 5 понятных блоков (Экран, Апскейлинг/FG, Качество мира/RT, Постобработка/HDR и сворачиваемые продвинутые опции), булевы настройки переведены на переключатели Liquid Glass, добавлены подсказки при наведении.

- **Собственная папка модов во вкладке «Моды»** — можно вручную указать или выбрать любую папку модов («Выбрать папку...» / «Применить» / «Сбросить»), она сохраняется в конфиге, используется браузером модов и передаётся в игру через `LARP_MODS_DIR`.

- **Живой статус «✓ Установлено» в браузере модов** — после загрузки мода из каталога PortWatch карточка сразу помечается как «✓ Установлено» и проверяет реальное наличие файлов в `mods/`, `plugins/` и `scripts/` (при удалении мода статус автоматически сбрасывается обратно на «Установить»).

- **Восстановлены снег и сугробы** — работают при включённом переключателе, в том числе вне новогодней темы; поддерживаются все 3 режима (Обычный / Заснеженный / Метель).
- **Исправлен вылет при выходе из «Линзы»** — стабильная работа кнопки «Назад» в обычном и полноэкранном режиме, сохраняется выбор боковой или нижней навигации.
- **Новые баннеры всех 8 вкладок** — единый тёмно-обсидиановый стиль **ZexM Obsidian + Vice City Neon-Noir**.
- **Перенос модов и плагинов между форками** — кнопка **«⇄ Перенести моды»** во вкладке «Моды» позволяет отдельно переносить `.dll` (`mods\`) и `.asi` (`plugins\`) с сопутствующими конфигами.
- **Автообновление ViceTwice и апдейтер без лимитов API** — автоматическая проверка релизов `ViceTwice` на `git.gtahub.st`, транзакционное обновление лаунчера с SHA-256 без ошибки 403, автосинхронизация рантаймов `D3D12` / `DLSS` / `SDL3` для **VODKA Continued**.

> **О составе установщика:** чистая установка `VIsion-Setup.exe` (Launcher Edition) содержит сам Windows-лаунчер, его ресурсы и исходники, и не включает игру, игровой сервер или сторонние моды. Существующие пользовательские файлы, сейвы и моды при обновлении не удаляются.

---

## Скриншоты лаунчера (v5.2.9)

<p align="center">
  <img src="docs/screenshots/readme_play.png" alt="Главная — Играть" width="100%" />
</p>
<p align="center">
  <img src="docs/screenshots/readme_coop.png" alt="Играть вдвоём (ViceTwice)" width="49%" />
  <img src="docs/screenshots/readme_mods.png" alt="Моды и перенос между форками" width="49%" />
</p>
<p align="center">
  <img src="docs/screenshots/readme_settings.png" alt="Настройки форков, графики и тем" width="49%" />
  <img src="docs/screenshots/readme_monitor.png" alt="VISION Monitor — диагностика сети и ПК" width="49%" />
</p>

---

## Возможности лаунчера

| Раздел | Что умеет |
|---|---|
| **Дизайн и 120 FPS (Rust Core)** | Тёмная тема **ZexM Obsidian** + оптический материал **Apple Liquid Glass v5** (HLSL-шейдеры преломления, упругие ползунки и переключатели), 120 FPS рендеринг и нативное Rust-ядро `vision_core.dll` для физики снега, заставки и SHA-256. |
| **Мультиплеер (Radmin VPN & Tailscale)** | Подключение к серверам и хостинг приватных комнат, автоматическое определение **Radmin VPN (`26.x.x.x`)** и **Tailscale (`100.x.x.x`)**, честный ICMP-пинг, карточка «Продолжить прошлую сессию» и игровой оверлей пинга. |
| **Играть вдвоём (ViceTwice)** | Встроенный **ViceTwice** с **автоматической проверкой и загрузкой обновлений** с `git.gtahub.st/EmberReD/vicetwice`, прямым подключением к другу в 1 клик, живыми приглашениями и настройкой `vicetwice.ini`. |
| **Поддержка VODKA Continued и других форков** | Основная поддержка **VODKA Continued** (`vodka-continued.exe`) с автопоиском и автоподгрузкой рантаймов (`D3D12`, `DLSS`, `Streamline`, `SDL3.dll`), а также **VODKA** и других форков. |
| **Менеджер модов и перенос между форками** | Установка модов из каталога **PortWatch**, с GitHub или с ПК, профили модов (`.disabled`), а также отдельное окно **«⇄ Перенести моды»** для раздельного переноса модов (`.dll`) и плагинов (`.asi`) между форками. |
| **VISION Monitor** | Диагностика сети и оборудования в реальном времени без выдуманных чисел: ICMP RTT, потери, джиттер, CPU/GPU/RAM/VRAM, графики за 60 сек / 5 мин и компактный оверлей поверх игры. |
| **Режим стримера и Центр восстановления** | Одним переключателем скрывает IP, никнеймы и пути во всех вкладках и оверлеях; безопасные снимки, резервные копии версий и транзакционное обновление по SHA-256 с откатом. |
| **Языки и оформление** | Полная локализация **RU / EN / UA**, 7 тем оформления, боковая или нижняя навигация, 3 режима снега, сугробы, гирлянда и облегчённый режим эффектов. |

---

## Быстрая установка

1. Скачай установщик **[VIsion-Setup.exe](https://github.com/strogoplugg/VIsion/releases/latest/download/VIsion-Setup.exe)** со страницы [Releases](https://github.com/strogoplugg/VIsion/releases/latest).
2. Запусти установщик — он установит лаунчер, шрифты, ассеты и создаст ярлык (существующие сейвы и моды не затрагиваются).
3. Открой лаунчер, укажи папку GTA VI и форк (**VODKA Continued** / **VODKA**) во вкладке **«Настройки»** — и можно играть!

---

## Сборка из исходников

Требуется Windows 10/11 с `.NET Framework 4.8` (`csc.exe`):

```powershell
cd src
.\Build.cmd
```

Для сборки чистого установщика Launcher Edition:

```powershell
python packaging\build-launcher-only-setup.py . VIsion-Setup.exe
```
