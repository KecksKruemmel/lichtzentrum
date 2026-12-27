<picture>
  <source media="(prefers-reduced-motion: reduce)" srcset="docs/brand/banner-still.webp">
  <img src="docs/brand/banner.webp" width="100%" alt="Lichtzentrum">
</picture>

<p align="center">
  Steuert das Licht von PC und Tastatur. Eine kleine Windows-App, kein Konto, kein Treiber.
</p>

<p align="center">
  <img alt="Windows 10 und 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-ffb891?style=flat-square&labelColor=0c0b10&logoColor=white">
  <img alt="C# und WPF" src="https://img.shields.io/badge/C%23-WPF-ffb891?style=flat-square&labelColor=0c0b10&logoColor=white">
  <img alt="Adminrechte nicht nötig" src="https://img.shields.io/badge/Adminrechte-nicht%20n%C3%B6tig-ffb891?style=flat-square&labelColor=0c0b10&logoColor=white">
  <img alt="Lizenz MIT" src="https://img.shields.io/badge/Lizenz-MIT-ffb891?style=flat-square&labelColor=0c0b10&logoColor=white">
</p>

<p align="center">
  <a href="https://github.com/KecksKruemmel/lichtzentrum/releases/latest/download/Lichtzentrum.exe"><img src="docs/brand/dl_peach.webp" height="46" alt="Lichtzentrum herunterladen"></a>
  <a href="https://discord.gg/bPB3p9ranD"><img src="docs/brand/discord.webp" height="46" alt="Discord"></a>
</p>

Ich wollte nur, dass mein PC in meiner Farbe leuchtet. Dafür lief bei mir dauernd SignalRGB, und das hat nebenbei auch noch die Lüfter geregelt. Also habe ich mir etwas Eigenes gebaut, das nur Licht macht.

![Das Fenster](docs/app.png)

## Läuft das bei mir?

Wahrscheinlich nur, wenn du die gleichen Teile hast:

| Gerät | Was leuchtet |
|---|---|
| MSI MAG B650 TOMAHAWK WIFI (MS-7D75) | beide ARGB-Anschlüsse und beide 12-V-Anschlüsse |
| be quiet! Dark Mount | alle Tasten und der Rand |

> [!WARNING]
> Die App prüft vor dem Senden den Namen des Mainboards. Bau diese Prüfung nicht aus. Ein anderes Board erwartet andere Daten, und falsche Pakete können den Lichtchip kaputt machen.

RAM-Licht geht nicht. Dafür bräuchte es einen Treiber tief im System, und den wollte ich nicht.

## Was drin steckt

* 48 Effekte, einige davon reagieren auf Musik
* Im Spiel reagiert das ganze Licht mit: Feuer, Lava, Frost, Gift, Treffer, Explosionen und mehr, je nachdem was das Spiel meldet
* 12 Themes, hell und dunkel, die sofort umschalten
* Sechs Sprachen: Deutsch, Englisch, Französisch, Spanisch, Polnisch, Türkisch
* Jeder Kanal kann seinen eigenen Effekt haben, die Tastatur lässt sich Taste für Taste bemalen
* 6 fertige Szenen und Platz für 12 eigene
* Eine Szene pro Programm, zum Beispiel Film, sobald VLC vorn ist
* Zeitplan, Schlummer, dunkel bei gesperrtem PC
* Farbabgleich, damit Weiß auf jedem Gerät nach Weiß aussieht

<p align="center"><img src="docs/effekte.png" alt="Auswahl der Effekte" width="690"></p>

## Spiele-Licht

Das Licht zeigt, was im Spiel los ist: wenig Leben wird rot, ein Kill blitzt grün, beim Auto wandert die Drehzahl über die Lüfter.

<p align="center"><img src="docs/spiele.webp" alt="Das Zimmer bei verschiedenen Spielen" width="690"></p>

| Spiel | Woher die Daten kommen |
|---|---|
| CS2 | Game State Integration von Valve |
| War Thunder | die Seite, die das Spiel selbst auf Port 8111 anbietet |
| BeamNG.drive | OutGauge |
| Minecraft (Fabric) | die kleine Mod im Ordner `minecraft` |
| Roblox und Steam-Spiele | Farben vom Spielfenster und Bass |

Die App liest keinen Speicher von Spielen und greift nicht in sie ein. Bei Spielen ohne eigene Daten pulsiert auch deine Musik mit, die hört sie genauso.

Für CS2 legt die App eine Datei in den Spielordner, bei BeamNG trägt sie drei Zeilen in die Einstellungen ein. Wenn du das Spiele-Licht ausschaltest, nimmt sie beides wieder weg.

## Installieren

Lade die [`Lichtzentrum.exe`](https://github.com/KecksKruemmel/lichtzentrum/releases/latest/download/Lichtzentrum.exe) herunter und starte sie. Mehr Dateien braucht sie nicht. Beende vorher SignalRGB und andere Lichtprogramme, sonst schreiben zwei gleichzeitig auf die Lampen.

Die Datei ist nicht signiert, deshalb warnt Windows beim ersten Start vielleicht. Wenn du ihr nicht traust, bau sie selbst.

## Selbst bauen

Du brauchst nichts extra, der Compiler steckt schon in Windows.

```bat
build.cmd
test.cmd
powershell -ExecutionPolicy Bypass -File install.ps1
```

`install.ps1` kopiert die App nach `%LOCALAPPDATA%\Programs\Lichtzentrum`, legt Verknüpfungen an und startet sie ab jetzt mit Windows. Beim Aktualisieren bleibt der Schalter „Mit Windows starten“, wie du ihn gestellt hast.

Die Mod für Minecraft baust du mit JDK 25:

```bat
cd minecraft
gradlew -Pmc=1.21.11 build
gradlew -Pmc=26.1.2 build
```

Die erste Datei passt für 1.20 bis 1.21.11, die zweite ab 26.1.

**Wieder loswerden:** App über das Symbol neben der Uhr beenden, dann den Ordner, die Verknüpfungen und den Eintrag `Lichtzentrum` unter `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` löschen. Schalte vorher das Spiele-Licht aus.

## Befehle

Läuft die App schon, schickt ein zweiter Aufruf nur den Befehl. Praktisch für Stream Deck oder Skripte.

```bat
Lichtzentrum.exe farbe FFB891
Lichtzentrum.exe effekt aurora
Lichtzentrum.exe hell -10
Lichtzentrum.exe szene party
Lichtzentrum.exe schlummer 30
Lichtzentrum.exe toggle
```

| Tasten | |
|---|---|
| `Strg+Alt+L` | Licht an und aus |
| `Strg+Alt+Bild auf` / `Bild ab` | heller und dunkler |
| `Strg+Alt+Pos1` | nächste Szene |

## Datenschutz

Die App geht nicht ins Internet. Sie lauscht nur auf dem eigenen PC (`127.0.0.1`, Ports 12771 und 12772) auf Meldungen der Spiele. Bild und Ton wertet sie im Arbeitsspeicher aus und speichert nichts davon.

## Hilfe

Fragen oder Ideen? Komm auf den [Kecks Support-Discord](https://discord.gg/bPB3p9ranD).

## Lizenz

[MIT](LICENSE)

<br>

<p align="center"><sub>Gebaut von Kecks_Krümmel</sub></p>
