**English** | [Deutsch](README.de.md)

# CATS

<img src="src/Cats/Assets/cats-logo.svg" width="96" alt="CATS logo" />

**C**ertificate & **A**CL **T**ool for http.**S**ys – a Windows tool for managing HTTP.SYS **URL reservations (URL ACLs)** and **SSL certificate bindings**. A completely redesigned successor of *HttpSysConfig*.

## Runtime & distribution

- **A single EXE** (~270 KB) – no additional files, no installation.
- Targets **.NET Framework 4.6.2** (WPF), which ships with **Windows 10 1607+, Windows 11 and Windows Server 2016/2019/2022/2025**. No .NET 8/10 runtime needs to be installed.
- Talks to the HTTP Server API (`httpapi.dll`) directly – no `netsh` calls, so it is fast and independent of the OS language.

**Build:** run `build-release.cmd` → `publish\CATS.exe`, or open `Cats.slnx` in Visual Studio 2026.

## Features

**URL reservations**
- List with instant search (multiple terms), sorting and reorderable columns
- Create, edit, duplicate; permissions per account: *Listen* (GX) and *Delegate* (GW)
- Account lookup by name or SID, quick selection of common accounts
- Expert mode for editing the SDDL directly (enabled automatically when the SDDL cannot be simplified losslessly)
- **Delete multiple entries at once** (Ctrl/Shift + click, Ctrl+A, Del)

**SSL bindings**
- IP:port, **hostname:port (SNI)** and **Central Certificate Store**
- Certificate status right in the list (valid / expiring soon / expired / missing)
- Certificate picker for all stores of the local computer, Windows certificate viewer
- All options: client certificate checks, revocation checking, CTL, plus HTTP/2, QUIC, TLS 1.2/1.3, legacy TLS and OCSP switches
- Editing without an outage window (`HttpUpdateServiceConfiguration`, fallback with rollback)
- **Delete multiple entries at once**

**General**
- **English / German UI** – switch under *Settings & help*; takes effect immediately and is remembered (`HKCU\Software\CATS\Language`). Default: English.
- **Theme light / dark / use Windows setting** – switch under *Settings & help*; takes effect immediately and is remembered (`HKCU\Software\CATS\Theme`)
- Windows 11 look using the Windows accent color
- Export the selection (or all entries) as a restorable `netsh` script; copy entries as netsh commands

## Required permissions

| Action | Rights |
|---|---|
| **View** URL reservations and SSL bindings, read certificates, export | **Standard user** is sufficient |
| Create / change / delete URL reservations | **Administrator (elevated)** – *exception:* an account with the "Delegate" right on a reservation may manage reservations below it without admin rights |
| Create / change / delete SSL bindings | **Always administrator (elevated)** – there is no delegation |

CATS therefore deliberately starts **without** a UAC prompt (`asInvoker`). If a change requires more rights, it offers to **restart as administrator** (UAC / `runas`) and reopens the same page. Standard users enter the credentials of an administrator account.

## Translations

All UI texts live in `src/Cats/Localization/Strings.en.xaml` and `Strings.de.xaml` (same keys). To add a language, copy one of them, translate it, and register it in `Loc.Normalize` and in the language dropdown of the settings page.

## Keyboard shortcuts

Ctrl+N new · Enter/double-click edit · Del delete · Ctrl+F search · F5 refresh · Ctrl+1/2 switch page

## Command-line options

`--page=url|ssl|info` start page · `--lang=en|de` language · `--theme=dark|light` force the theme for this start only

## Author & license

**Author:** © 2026 Johannes Gritsch · <office@gritsch.dev>

CATS is free software licensed under the **GNU General Public License v3.0 or later** (`GPL-3.0-or-later`, see [`LICENSE`](LICENSE)). Copyleft: copies you pass on – including modified versions – must again be licensed under the GPL and come with their source code. CATS is provided WITHOUT ANY WARRANTY.

CATS is a complete rewrite and successor of *HttpSysConfig*, which is also licensed under the GPL-3.0.

License compliance notes:
- The EXE contains the full license text and shows author, license and the warranty disclaimer under *Settings & help → About CATS* (GPL-3.0 §0 "Appropriate Legal Notices").
- Every source file carries a copyright header with `SPDX-License-Identifier: GPL-3.0-or-later`.
- Anyone who distributes the EXE must also provide the corresponding source code (e.g. via a public repository).
