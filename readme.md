# Resort Empire – Paradise Tycoon

Paradise Tycoon je mobilná 2D hra pre Android vytvorená v hernom engine Unity. Hráč buduje rezort na tropickom ostrove: víta vlny hostí, prideľuje pracovníkov do budov, vylepšuje budovy až na 5. úroveň a plní požiadavky VIP hostí. Tento repozitár obsahuje zdrojový projekt hry.

## Stiahnutie hry

Hotové APK sú v [Releases](https://github.com/LxLeoXu/Resort-Empire-Paradise-Tycoon/releases) ako súbor `ParadiseTycoon2D.apk`. Každý šprint má jednu verziu (v0.4.0 = šprint 4).

## Použitá verzia Unity

- **Verzia:** Unity 6.3 LTS (6000.3.26f1)
- **Šablóna projektu:** Universal 2D (URP)
- **Cieľová platforma:** Android 7.1 a novší (API 25), len 64-bit ARM (arm64-v8a), IL2CPP
- **Orientácia obrazovky:** na šírku, otáča sa podľa telefónu
- **Obrazovka:** navrhnutá pre pomer strán 20:9; na užších obrazovkách sa kamera oddiali a ovládanie ostáva v bezpečnej oblasti (SafeArea)

## Otvorenie projektu

1. Nainštalujte Unity Hub.
2. Nainštalujte Unity 6.3 LTS (6000.3.26f1).
3. Pri inštalácii pridajte moduly:
   - Android Build Support
   - Android SDK & NDK Tools
   - OpenJDK
4. Stiahnite alebo naklonujte tento repozitár.
5. V Unity Hub kliknite na **Add → Add project from disk**.
6. Vyberte priečinok projektu a otvorte ho. Prvé otvorenie trvá niekoľko minút, kým Unity naimportuje všetky súbory.
7. Otvorte scénu `Assets/Scenes/SampleScene.unity`. Je to jediná scéna hry.

## Štruktúra projektu

| Priečinok | Obsah |
|---|---|
| `Assets/Scenes` | `SampleScene.unity`, jediná scéna hry |
| `Assets/Scripts` | kód hry: `Buildings`, `People`, `Waves`, `UI`, `Island`, `Persistence` (ukladanie hry), `Tutorial`, `Audio`, `Resources` |
| `Assets/Prefabs` | budovy, ostrov, lode, postavy, horná lišta a okná (`Panels`) |
| `Assets/Art` | grafika ostrova, budov, postáv, lodí, efektov a UI |
| `Assets/Audio` | hudba hry (`Music_WarmSea.ogg`, vygenerovaná v ElevenLabs), prehráva ju `Resources/GameAudio.prefab` |
| `Assets/Shaders` | voda, vlny pri pobreží, vietor a žiara |
| `Assets/Data` | vlny hostí (`PrototypeWaves.asset`) a VIP hostia |
| `Assets/Localization` | texty hry (`GameTexts`), zatiaľ len angličtina |
| `Docs` | [štýlový list obrazoviek](Docs/style_sheet.png): písmo, farby, tlačidlá a okná |

## Práca s vetvami

- `develop`: aktuálny vývoj. Každá úloha má vlastnú vetvu z `develop` (napríklad `feature/SCRUM-562-tutorial`) a do `develop` sa vracia cez Pull Request s revíziou.
- `main`: vydané verzie. Na konci šprintu vznikne vetva `release/vX.Y.0` z `develop`, ide cez Pull Request do `main`, dostane tag `vX.Y.0` a v Releases sa k nej pridá APK.

## Postup vytvorenia APK

1. Otvorte projekt v Unity.
2. V hornom menu vyberte **File → Build Profiles**.
3. V zozname platforiem vyberte **Android**.
4. Ak Android nie je aktívny, kliknite na **Switch Platform**.
5. Skontrolujte, či je v zozname scén len `Scenes/SampleScene`. Scéna, ktorá v projekte chýba, zastaví celé zostavenie.
6. Uistite sa, že možnosť **Build App Bundle (Google Play)** nie je zaškrtnutá.
7. Pri novej verzii zvýšte v **Edit → Project Settings → Player → Other Settings** hodnoty **Version** (napríklad 0.5.0) a **Bundle Version Code** (napríklad 5).
8. Kliknite na **Build**.
9. Vyberte umiestnenie a uložte súbor ako `ParadiseTycoon2D.apk`.
10. Počkajte na dokončenie zostavenia (asi 7 až 8 minút, APK má okolo 100 MB).

## Testovanie APK

1. Preneste vytvorený APK súbor do telefónu s Androidom.
2. Otvorte APK súbor.
3. V prípade potreby povoľte inštaláciu aplikácií z daného zdroja.
4. Nainštalujte a spustite aplikáciu **Paradise Tycoon**.
5. Overte, či sa hra otvorí na ostrove s oknom dennej odmeny. Pri prvej hre po jeho zatvorení začne tutoriál.

Ak inštalácia zlyhá, najprv odinštalujte starú verziu. Android nedovolí nainštalovať APK s nižším Bundle Version Code ani APK zostavené na inom počítači (má iný podpis). Odinštalovanie zmaže aj uloženú hru.

Aplikáciu je možné nainštalovať bez použitia Google Play.
