<p align="center">
  <img src="assets/vice-sunset.jpg" alt="VIsion Launcher Banner" width="100%" />
</p>

<h1 align="center">
  <img src="assets/revi-icon.png" alt="VIsion Icon" width="38" valign="middle" />
  &nbsp;VIsion Launcher
</h1>

<p align="center">
  <b>Универсальный лаунчер для мультиплеера, кооператива и модов GTA VI (Radmin VPN • Tailscale • ViceTwice • Split Screen • VODKA)</b>
</p>

<p align="center">
  <a href="https://github.com/strogoplugg/VIsion/releases/latest">
    <img src="https://img.shields.io/badge/Скачать-VIsion%20Setup-ff5ea8?style=for-the-badge&logo=windows" alt="Download VIsion Setup" />
  </a>
  <a href="https://github.com/strogoplugg/VIsion/releases/tag/VIsion">
    <img src="https://img.shields.io/badge/Версия-v2.11.24-38bdf8?style=for-the-badge" alt="Version" />
  </a>
  <img src="https://img.shields.io/badge/Платформа-Windows%2010%2F11%20x64-191d34?style=for-the-badge" alt="Windows x64" />
</p>

---

## Возможности лаунчера

| Раздел | Что умеет |
|---|---|
| **Мультиплеер (Radmin VPN & Tailscale)** | Подключение к серверам и хостинг приватных комнат (до 10 игроков), автоматическое определение **Radmin VPN (`26.x.x.x`)** и **Tailscale (`100.x.x.x`)**, честный ICMP-пинг и оверлей пинга в игре. |
| **Играть вдвоем (ViceTwice)** | Встроенный ASI-плагин **ViceTwice v0.6.0** (установка в `plugins` в 1 клик), прямое подключение к другу через лаунчер, живые приглашения и настройка `vicetwice.ini`. |
| **Split Screen (Friendzone)** | Запуск локального разделённого экрана GTA VI с автозагрузкой и интеграцией Friendzone. |
| **Поддержка всех форков** | **VODKA**, **Larpcity**, **VIctory Bogdy**, **PengVIn** и **Friendzone** с автоопределением и переключением. |
| **Графика и цвета шейдеров VODKA** | Двусторонняя синхронизация `settings.ini` и `VODKA\launcher-config.json`: DLSS / FSR / XeSS, Frame Generation (2x–4x), MFG Unlocker, NVIDIA Reflex, Ray Tracing, Ray Reconstruction, плотность трафика/NPC и **цвета окна компиляции шейдеров и оверлеев F9/F10 (`LARP_OVERLAY_THEME`)**. |
| **Менеджер модов + эксклюзивный мод** | Установка модов из каталога PortWatch, по ссылке GitHub или с ПК (автоперенос `.asi` → `plugins`, `.dll` → `mods`), плюс эксклюзивный музыкальный мод **Spotify + Yandex Music + BassBoost** от *hollyplugg*. |
| **Социальный хаб и профили** | Друзья, живые приглашения с верхним баннером, настраиваемые профили с аватарками, шапками и темами оформления, Discord Rich Presence. |
| **Темы и новогоднее оформление** | Светлые, тёмные и праздничные темы, падающий снег (3 режима: Обычный / Заснеженный / Метель), гирлянда, сугробы и глянцевые кнопки. |

---

## Галерея

<p align="center">
  <img src="assets/coast-pair.png" alt="VIsion Coast Artwork" width="49%" />
  <img src="assets/tabs/mod_hollyplugg_bg.jpg" alt="Exclusive Music Mod" width="49%" />
</p>
<p align="center">
  <img src="assets/tabs/tab_host.jpg" alt="Radmin Host" width="32%" />
  <img src="assets/tabs/tab_split.jpg" alt="Co-op & Split Screen" width="32%" />
  <img src="assets/tabs/tab_mods.jpg" alt="Mods Manager" width="32%" />
</p>

---

## Быстрая установка

1. Скачай установщик **[ReVIved-Radmin-Setup.exe](https://github.com/strogoplugg/VIsion/releases/download/VIsion/ReVIved-Radmin-Setup.exe)** со страницы [Releases](https://github.com/strogoplugg/VIsion/releases).
2. Запусти установщик — он сам распакует лаунчер, шрифты, ассеты и создаст ярлык.
3. Открой лаунчер, укажи путь к папке GTA VI и форку (например, **VODKA**) во вкладке **«Настройки»** — и можно играть!

---

## Сборка из исходников

Требуется Windows 10/11 с предустановленным `.NET Framework 4.8` (`csc.exe`):

```powershell
cd src
.\Build.cmd
```

Для сборки полного установщика `ReVIved-Radmin-Setup.exe`:

```powershell
powershell -ExecutionPolicy Bypass -File .\src\Build-Setup.ps1
```
