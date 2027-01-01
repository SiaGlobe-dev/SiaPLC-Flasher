<!-- SiaGlobe · Документ ИИ · MANIFEST-DOC-AI · описывает: SiaPLC-Flasher v0.1.47 · дата: 2026-12-31 · проверено: да -->

# SiaPLC-Flasher

**Portable ESP32 / ESP32-S3 flasher, live Serial monitor and NVS Wi-Fi provisioning for Windows — one native window, no PlatformIO, no Python, no WebView2.**

🏠 **All SiaGlobe ecosystem programs:** [github.com/SiaGlobe-dev](https://github.com/SiaGlobe-dev)

SiaPLC-Flasher flashes ready-made `.bin` images, watches the UART output of the board, finds its IP address
and changes the board's Wi-Fi credentials in the field. It ships as a small native Avalonia application and
talks to other ecosystem tools through the local named pipe `\\.\pipe\sia.flasher` — no TCP ports.

## Four signature themes

| LUMA-1 — light, friendly workshop | VECTRA-9 — dark tactical console | KIBER-7 — bright classroom stand |
|---|---|---|
| Warm cream surface, orange accent, soft 12 px corners and large readable labels. Made for classrooms, beginners and field work in daylight. | Graphite background, cyan `#00E5FF` / `#38BDF8` lines, strict grid, HUD corner brackets and a system log; every button, field, list and toggle follows the strict 2 px square geometry. Made for engineers and night shifts. | Clean blue-and-white workspace with clear blue highlights, calm contrast and soft 12 px corners. Made for learning, demos and bright rooms. |

**QUBIT-11 — dark blue engineering theme.** Deep navy surfaces, blue `#2F7BFF` accents, blue-green
progress and readable light text. Made for long engineering sessions and matches the QUBIT-11 palette
of SiaPLC-FBD-Mini.

![SiaPLC-Flasher in the LUMA-1 theme](https://raw.githubusercontent.com/SiaGlobe-dev/SiaPLC-Flasher/v0.1.47/showcase/screen-luma-1.png)

![SiaPLC-Flasher in the VECTRA-9 theme](https://raw.githubusercontent.com/SiaGlobe-dev/SiaPLC-Flasher/v0.1.47/showcase/screen-vectra-9.png)

![SiaPLC-Flasher in the KIBER-7 theme](https://raw.githubusercontent.com/SiaGlobe-dev/SiaPLC-Flasher/v0.1.47/showcase/screen-kiber-7.png)

![SiaPLC-Flasher in the QUBIT-11 theme](https://raw.githubusercontent.com/SiaGlobe-dev/SiaPLC-Flasher/v0.1.47/showcase/screen-qubit-11.png)

Switch themes right in the window header: **LUMA-1** / **VECTRA-9** / **KIBER-7** / **QUBIT-11**. The choice is saved in
the Kit `ui.json` state. The same header has a compact **RU / EN / ZH** language selector and an update icon
that opens the named **SiaSetup-Core-SiaPLC-Applications.exe** from the parent installation folder. If the
installer is missing, fails to start or UAC is cancelled, a separate localized Kit window shows the full
expected path; the result is also shown in a visible notice at the top of the window. No update is started automatically.

## Features

- **Flashing through bundled `esptool.exe`** — a single merged image at `0x0` or a board-profile set of
  `bootloader.bin` / `partitions.bin` / `firmware.bin`. When `littlefs.bin` sits next to `firmware.bin`,
  the planner reads `partitions.bin`, finds the LittleFS/SPIFFS data partition (for example `0xC90000` on
  ESP32-S3) and adds it to the same flash operation, so the web panel and templates arrive together with the
  firmware. The form lists all files that will be flashed.
- **Smart baud switching** — separate Flash Baudrate and Monitor Baudrate lists (115200–921600). The tool closes
  the Serial monitor, flashes the board, shows stages *Connect → Erase → Writing blocks % → Verify → Reboot*,
  returns to the monitor baud rate and reopens the Serial monitor automatically. If high-speed sync fails, it
  falls back from 921600 to 460800 and retries.
- **Live Serial monitor with IP capture** — highlights SiaPLC system messages and extracts the board address
  from `FBD:IP=`, `IP:`, `STA IP:`, `http://192.168…` lines. The address appears in the **Board online** card
  with **Copy IP** and **Open dashboard in browser** buttons. The monitor and event log are AvaloniaEdit text
  fields with mouse selection and copy, word wrap, smooth scrolling and theme-coloured record kinds.
- **Erase and restart the board** — buttons left of **Flash**: **Erase board** wipes the entire flash via
  `esptool erase_flash` (bootloader, firmware, NVS, LittleFS) for a clean test start; **Restart** pulses the
  reset line over the selected COM port and keeps receiving the boot log. The program does not open the COM
  port on startup: the monitor is opened only by the user.
- **ZIP pack for taking home** — the **Pack ZIP** button needs no save dialog. It creates a
  `Прошивка-для-дома` folder next to the firmware, copies every required `.bin` there (`bootloader.bin`,
  `partitions.bin`, `firmware.bin`, `littlefs.bin` when present), writes a short instructions file and packs
  the same files into `SiaPLC-FBD-Mini-firmware.zip` right in that folder. The form shows a **ZIP saved here**
  box with the folder path so the files can be copied to a USB drive or taken to another PC.
- **Privacy eye in the header (SiaGlobe.UI.Kit)** — the standard `SiaPrivacyToggle` in the right side of the header is
  the only switch for sensitive data; its state is the Kit option `showSensitive` in `ui.json` (off by default).
  A crossed eye means masked: the board address reads `http://192.168.***.***`, and the Wi-Fi network name is
  partially masked (for example `MyHomeWiFi` → `My***Fi`) in the SSID field, profile list, statuses and log, while
  **Copy IP** and **Open dashboard in browser** keep working with the real full address. An open eye shows the real
  values. Toggling re-masks existing Serial monitor and journal lines immediately. The same option is the
  **Show sensitive data** checkbox in the Kit settings window. Screenshots and `capture_ui` previews are always
  captured with the mask on, without changing the saved option.
- **COM-port indicator** — in the board row, where the hide-IP toggle used to be, there is a read-only badge with a
  status dot, the selected port name and its state: **открыт** (green, Serial monitor open), **закрыт** (warning
  colour, port selected, monitor closed) or **COM-порт не выбран** (muted). It is not a button and never opens or
  closes the port.
- **Field Wi-Fi provisioning via NVS** — generates an NVS image for namespace `fbd-wifi` with keys `ssid`,
  `pass` and `origin=user`, writes it to the NVS partition (`0x9000`, size `0x5000` on ESP32-S3 by default),
  reboots the board and watches for the new IP. Compatible with SiaPLC-FBD-Mini firmware. Wi-Fi credentials live
  next to the executable in `_private/Network.private.json` (the private folder is excluded from git and release
  archives), matching the SiaPLC-FBD-Mini private-network convention.
- **Standard non-modal Kit settings** — the gear opens `SiaSettingsWindow` with Display (font size and interface
  scale applied immediately), Shortcut & Tray (`start_in_tray`, `open_maximized`), and About (version from the
  executable metadata, purpose of SiaPLC-Flasher and clickable author links). No local settings window remains.
- **Adaptive window and scrollable form** — the window fits the monitor work area at 125–150 % Windows scaling
  (base 1400×980 capped at 94 %, minimum 1100×700, scaled down to 1100×601 on a 1920×1140 work area at 125 %);
  the Serial monitor and the event log sit side by side (left Serial, right What's happening) inside the
  scrollable form, while cards keep their natural heights instead of stretching to fill the window.
- **SiaGlobe.UI.Kit shell and JSON localization** — the four themes, typography, settings and footer come from
  `SiaGlobe.UI.Kit`; `lang/ru.json`, `lang/en.json`, `lang/zh.json` hold all interface strings. Switching the language
  updates the header, captions, logs and status lines immediately.
- **SiaSetup update path** — the update icon in the header opens `SiaSetup-Core-SiaPLC-Applications.exe` from the
  parent folder of the installed program. A missing installer, launch error or cancelled UAC prompt opens a separate
  localized Kit warning with the full expected path; the result is also shown in the visible status notice at the top
  of the window. Nothing is downloaded or installed automatically, and no other file is substituted for the installer.
- **Named pipe `\\.\pipe\sia.flasher`** — JSON line protocol: `ping`, `state` / `info`, `show` / `window`,
  `load_and_flash`, `set_wifi`, `format_board`, `restart_board`, `pack_zip`, `capture_ui`, `capture_settings`, `open_settings`, `close_settings`,
  `set_theme`, `set_show_sensitive` (alias `set_privacy`), `set_hide_ip` (legacy inverse), `set_language`, `set_display`.
- **No hardcoded paths, ports, SSIDs or baud rates in code** — board profiles, baud options, Wi-Fi namespace
  keys and default settings live in the embedded `flasher.defaults.json`; runtime settings live in
  `flasher.config.json`, Wi-Fi credentials live in `_private/Network.private.json` next to the executable.
- **Theme-driven lightning mark** — the header, settings header, About card, tray and taskbar icon use the same
  rounded square plus lightning symbol; background is the theme `accent` and the symbol is `logo_fg`, so both
  header and tray follow the active JSON theme (no hardcoded icon colors).
- **Native Avalonia 12 / .NET 10** — no WebView2; custom-drawn progress bar and cards; program identity and
  version are read from the executable (`.csproj` metadata).
- **Tray and single instance** — close hides to tray, second instance raises the running window, and startup can
  be minimized to tray or maximized according to settings.
- **Debug UI preview only by flag** — `SiaPLC-Flasher.exe --ui-preview-port 0` starts a temporary local inspector
  on an ephemeral port; normal runs open no network ports.
- **Showcase passport `showcase/`** — `program.ru.json`, `program.en.json`, `program.zh.json`, previews
  `preview-luma-1.webp` / `preview-vectra-9.webp` / `preview-kiber-7.webp` / `preview-qubit-11.webp` and full-size screenshots
  `screen-luma-1.png` / `screen-vectra-9.png` / `screen-kiber-7.png` / `screen-qubit-11.png` are read directly by the SiaGlobe portal.
- **Витринный снимок своей рукой:** при запуске с `--ui-preview-port <порт>` есть
  `GET /api/shot?theme=luma-1&format=webp&quality=78&out=<путь.webp>` (или `format=png`).
  Захват `RenderTargetBitmap` теперь всегда исполняется в UI-нити — фоновый HTTP-запрос больше не роняет
  программу. Перед сохранением кадра `UiCaptureService` закрашивает пути и IP-адреса, найденные в
  видимых подписях и полях, фоном самой формы; маска на время съёмки включается принудительно
  (`SetMaskingForCapture`), не меняя опцию `showSensitive`, конфиг и рабочую форму. Главный кадр витрины — LUMA-1; полный —
  `screen-<тема>.png` без чужих фонов/теней и без скруглений, превью — `preview-<тема>.webp` 720×420
  (LUMA-1: качество около 78, ≤32 КБ). Остальные три темы — QUBIT-11, VECTRA-9, KIBER-7. Каждый кадр
  проверяется глазами на обрезку, скругления и приватность IP/SSID/путей.

## Named pipe protocol

One JSON object per line in, one JSON object per line out:

```json
{"cmd":"ping"}
{"cmd":"state"}
{"cmd":"load_and_flash","binPath":"C:\\firmware\\firmware.bin","port":"COM5","flashBaud":460800,"autoStart":true,"wait":true}
{"cmd":"set_wifi","ssid":"MyHomeWiFi","password":"example-password","port":"COM5","wait":true}
{"cmd":"format_board","port":"COM5","flashBaud":460800,"wait":true}
{"cmd":"restart_board","port":"COM5","wait":true}
{"cmd":"pack_zip"}
{"cmd":"capture_ui","theme":"vectra-9","outPng":"C:\\Temp\\flasher.png"}
{"cmd":"set_theme","theme":"kiber-7"}
{"cmd":"set_language","language":"en"}
{"cmd":"set_display","fontSize":20,"zoom":1.0}
{"cmd":"open_settings"}
{"cmd":"capture_settings","theme":"luma-1","language":"ru","outPng":"C:\\Temp\\settings.png"}
{"cmd":"set_show_sensitive","show":true}
{"cmd":"set_hide_ip","hide":true}
```

`state` returns the selected COM port, state (`idle` / `monitor` / `flashing`), the last found board IP, flash
progress, theme, language, interface scale, `start_in_tray`, `open_maximized`, `show_sensitive` (canonical Kit
option, `true` = sensitive data shown), `hide_ip` (legacy inverse), `com_indicator` (`port`, `open`, `state`),
update status and pipe statistics. `set_show_sensitive` writes the same `showSensitive` option as the header eye;
`set_hide_ip` is kept for older clients and calls the same path.

## Requirements and build

- Windows 10/11 x64, .NET 10 Desktop Runtime (framework-dependent single-file publish).
- `esptool.exe` is shipped next to the published EXE; updates are opened through SiaSetup.
- Release builds are produced by SiaPublish from `build.json`; version lives in `SiaPLC-Flasher.csproj`.

Repository layout:

```
SiaPLC-Flasher/
  Assets/            embedded defaults + application icon
  Controls/          FirmwareProgressControl, GridBackgroundControl, Loc, LogTextEditor
  lang/              ru.json, en.json, zh.json — interface dictionary
  Models/            config, board profile, theme palettes, flash plan
  Services/          config, DPAPI, localization, KitTheme adapter, serial monitor, esptool, NVS, pipe, capture, update launcher
  ViewModels/        MVVM view models, language/theme options, commands
  Views/             MainWindow on SiaGlobe.UI.Kit; application body built in code, settings from the kit
  showcase/          showcase passport (RU/EN/ZH) and LUMA-1 / VECTRA-9 / KIBER-7 / QUBIT-11 screenshots
  config.json        runtime contour settings (pipe name)
  build.json         SiaPublish build contract
  LICENSE            MIT
```

## Кратко по-русски

**SiaPLC-Flasher** — портативная нативная утилита для Windows (C# / .NET 10 / Avalonia 12, без WebView2):
прошивает готовые `.bin` в ESP32 и ESP32-S3 без PlatformIO и Python, показывает этапы прошивки, ведёт живой
Serial-монитор с подсветкой сообщений SiaPLC и автоматическим поиском IP платы, а также записывает Wi-Fi
в NVS-раздел `fbd-wifi` без пересборки прошивки. Четыре фирменные темы `SiaGlobe.UI.Kit` переключаются в шапке:
**LUMA-1**, **VECTRA-9**, **KIBER-7** и **QUBIT-11**. Рядом в шапке — компактный
переключатель языков **RU / EN / ZH** и иконка проверки обновлений, открывающая именной `SiaSetup-Core-SiaPLC-Applications.exe`. Шестерёнка открывает
штатное немодальное окно настроек Kit: отображение (размер шрифта и масштаб с мгновенным применением),
ярлык и трей, сведения о программе с назначением SiaPLC-Flasher, версией из exe и кликабельными ссылками.
При отсутствии установщика, ошибке запуска или отмене UAC появляется отдельное локализованное окно Kit с полным ожидаемым путём; краткий результат также виден в строке вверху окна. Все подписи
интерфейса вынесены в JSON-словари `lang/`; знак программы (квадрат с молнией) в шапке и
трее берёт цвета из активной темы. Окно подстраивается под рабочую область экрана при масштабе 125–150 %;
Serial-монитор слева и блок «Что происходит» справа — текстовые поля AvaloniaEdit с выделением, копированием,
переносом строк и цветными метками; они часть прокручиваемой формы, карточки не растягиваются насильно.
Слева от кнопки «Прошить» находятся «Очистка платы» (полное стирание flash через `esptool erase_flash`) и
«Перезапуск» (импульс сброса по COM-порту для быстрого тестирования). При запуске COM-порт свободен — монитор
открывает только пользователь. Кнопка «Упаковать ZIP» работает без выбора места сохранения: она создаёт рядом
с прошивкой папку `Прошивка-для-дома`, кладёт туда все нужные для прошивки `.bin` (`bootloader.bin`,
`partitions.bin`, `firmware.bin`, `littlefs.bin`), памятку `ПРОЧТИ-МЕНЯ.txt` и архив
`SiaPLC-FBD-Mini-firmware.zip`; на форме появляется окно «ZIP сохранён тут» с путём к папке. Если рядом с
`firmware.bin` есть `littlefs.bin`, он автоматически включается в общий набор прошивки по адресу раздела из
`partitions.bin`. В теме **VECTRA-9** все кнопки, поля ввода, выпадающие списки и переключатели — строго квадратные
(2 px), в **LUMA-1** и **KIBER-7** — мягкие скругления 12 px. Справа в шапке — штатный глазик приватности Kit
(`SiaPrivacyToggle`): перечёркнутый глаз скрывает адрес платы как `http://192.168.***.***`, а имя Wi-Fi сети
(например, `MyHomeWiFi` → `My***Fi`) — в поле SSID, списке профилей, статусах и журнале, не мешая копированию и
открытию пульта по реальному адресу; открытый глаз показывает реальные значения. Состояние живёт в опции ядра
`showSensitive` (`ui.json`), и тот же флажок «Показывать чувствительные данные» есть в штатных настройках Kit.
При переключении уже существующие строки монитора и журнала маскируются сразу. В строке платы на месте прежней
кнопки скрытия IP — индикатор COM-порта: точка состояния, имя выбранного порта и подпись «открыт»/«закрыт»/
«COM-порт не выбран»; это не кнопка, порт он не открывает. Сводка о выбранном наборе файлов с подсказкой
«Для переноса на другой компьютер…» выделяется красным цветом темы (`FlAlarmBrush`) и жирным шрифтом; обычные
сообщения о прошивке остаются в обычном цвете. Рабочие настройки хранятся в `flasher.config.json`, Wi-Fi — в `_private/Network.private.json` рядом с
программой (папка `_private` не попадает в git и архивы); локальное управление — через именованный канал
`\\.\pipe\sia.flasher` без IP-портов. Паспорт витрины с описаниями на русском, английском и китайском и
скриншотами четырёх тем лежит в `showcase/`.

Полезные ссылки: [сайт SiaGlobe](https://siaplc.ru) · [автор во ВКонтакте](https://vk.ru/siaplc).

## License

MIT © 2026 Elena Me · SiaGlobe. See [LICENSE](LICENSE).

---

SiaPLC-Flasher · SiaGlobe © 2026 · Site: <https://siaplc.ru> · Author: Elena Me — <https://vk.ru/siaplc> · License: [MIT](LICENSE) · MANIFEST-CODE-MIT
