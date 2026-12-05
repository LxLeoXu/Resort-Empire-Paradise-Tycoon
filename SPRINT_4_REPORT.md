# Sprint 4 – kontrola Paradise Tycoon

Dátum: 5. 12. 2026. Projekt: Unity 6000.3.26f1. Kontrola pracovného stromu vrátane už existujúcich necommitnutých zmien.

## Manažérske zhrnutie

Celkový stav: **PARTIALLY DONE**. Existujúca implementácia pokrýva väčšinu funkcionality. Boli vykonané cielené opravy zobrazovania počas vlny, referencií prefabov, stavenísk, S2 a vývojárskeho UI. Nové testy správania a assetov Sprintu 4 prešli. Celý batch beh má však výsledok **8 úspešných sád z 10, exit code 1**: dve existujúce sady zlyhali a ich príčiny sú uvedené nižšie. Vizuálne prijatie mobilného rozloženia a správanie na Android zariadení ešte nemožno označiť za DONE.

Gems už používali `ResourceCounter`; ďalší `GemsHUDCounter` nebol pridaný. Výpočty spokojnosti, odmeny, ceny stavieb, odomykanie po vlnách 3/6, lokalizácia a formát uloženia zostali zachované. Nič nebolo commitnuté ani pushnuté.

## Rozsah a ochrana existujúcej práce

Pred začiatkom boli zmenené oba fonty Rubik, `BuildingActionMenu.prefab`, `S5_UpgradeModal.prefab`, `SampleScene.unity` a `BuildingSpot.cs`. Súbory `MoveWorkerCentering.cs` a `WelcomeGuestsVisibility.cs` vrátane meta súborov už existovali ako untracked. Ich implementácia bola skontrolovaná a upravená, nie duplikovaná.

Zmeny fontov a S5 neboli prepisované ani vracané. Manuálne umiestnenie stavebných tlačidiel a ostatné nesúvisiace scene overrides zostali zachované. Hlavná scéna je jediná zapnutá scéna v EditorBuildSettings; samostatná `WaveRewardsS4.unity` nie je zapnutou build scénou.

## Stav SCRUM úloh a akceptačné kritériá

Zadanie neposkytuje samostatné názvy každého podtasku. Nasledujúce skupiny preto výslovne pokrývajú všetky uvedené ID bez vymýšľania ich individuálneho rozsahu. DONE znamená dokončené uvedené overenie, nie automaticky vizuálne prijatie celého ticketu.

| Úlohy | Stav | Overenie a zostávajúce kritériá |
|---|---|---|
| SCRUM-650, SCRUM-651, SCRUM-652, SCRUM-653, SCRUM-654 | IMPLEMENTED – NEEDS TESTING | SampleScene má Gems `resourceType: 5`, čo je `ResourceType.Gems`, a platný TMP text. Add/Spend/Restore publikujú zmenu zdroja, counter sa inicializuje zo správcu. Bez duplicitného skriptu. Vizuálny TopHUD na 20:9 a veľké hodnoty treba overiť. |
| SCRUM-657, SCRUM-659, SCRUM-660 | IMPLEMENTED – NEEDS TESTING | Welcome Guests reaguje na `WaveSession.StateChanged`, vrátane obnovy uloženia, a počas Running vypína alpha, interakciu aj raycasty. Viditeľnosť už nezávisí od `Button.interactable`. Ochrana opakovaného štartu zostáva vo WaveManager aj WaveSession. |
| SCRUM-658 | PARTIALLY DONE | Opravená šírka a ukotvenie S2, vertikálne natiahnutie ScrollArea, explicitný viewport a medzera po odstránenej spokojnosti. Slide kód zostal zachovaný. Úplná čitateľnosť a nezakrývanie budov na všetkých pomeroch strán nie sú vizuálne potvrdené. |
| SCRUM-661, SCRUM-662, SCRUM-663, SCRUM-664 | IMPLEMENTED – NEEDS TESTING | Plus Image referencie doplnené do oboch miest. Sivá farba nemení klikateľnosť; S9 používa AREA LOCKED pri nedostupnej oblasti. Pool po dokončení vlny 3, Bungalow po 6. Existujúce ceny 1 200/2 500 a BuildReadyBadge zachované. Nákup a restore deaktivujú obsadené miesto. Potrebný integračný test dotyku a reloadu. |
| SCRUM-665, SCRUM-666, SCRUM-667, SCRUM-668 | IMPLEMENTED – NEEDS TESTING | Move Worker sa centruje podľa Running, nie podľa náhodne skrytého Upgrade. Obnova pôvodnej polohy pri zatvorení a konci vlny; referencie uložené v základnom prefabe. Odstránené per-frame centrovanie. Upgrade ostáva skrytý aj pri maximálnej úrovni podľa pôvodného pravidla CanUpgrade. |
| SCRUM-557, SCRUM-676, SCRUM-677, SCRUM-678, SCRUM-679 | IMPLEMENTED – NEEDS TESTING | SatisfactionSection je neaktívna aj v základnom S2 prefabe; binder odstránený z prefabu, vyčistený zastaraný removal override v scéne. S4 text a výpočty spokojnosti/odmien zachované. Vizuálne potvrdiť S2 → S4. |
| Vývojárske/debug UI | IMPLEMENTED – NEEDS TESTING | Nový hlavný opt-in prepínač je predvolene false; v produkčnej kompilácii sa zapnutie ignoruje. Nástroje zostávajú dostupné pre vývoj. Potvrdiť čistý release APK a vývojársky opt-in. |

## Nájdené implementácie

- `ResourceCounter.Start` načíta počiatočnú hodnotu a odoberá `ResourceManager.OnResourceChanged`. `GameStateAdapters.RestoreResources` posiela notifikácie aj po načítaní. Nová hra má predvolene 0 Gems; scene TMP placeholder 50 nepredstavuje skutočný počiatočný zostatok.
- Gems je rozšírenie TopHUD v SampleScene. Základný `Assets/Prefabs/TopHUD/Canvas.prefab` obsahuje pôvodné meny, nie samostatný Gems counter. Samostatné použitie tohto prefabu preto nie je ekvivalentom hotového HUD zo SampleScene.
- `WaveSession.StartWave` odmieta ďalší štart počas Running; WaveManager navyše kontroluje restore, pauzu, nevyzdvihnutý výsledok a plavbu hostí.
- `AreaUnlockUI` má lokalizované stavy AREA LOCKED, nedostatok mincí a nákup; BuildingSpot opätovne kontroluje oprávnenie pri nákupe. `RestoreBuilding` neúčtuje mince ani znovu nepridáva ResortValue.
- `ConstructionSite` a `BuildReadyBadge` už poskytujú pripravený plus, cenu/nedostatok mincí a efekty SCRUM-18. Nebola vytvorená druhá cenovka.
- S2 používa ScrollRect, RectMask2D, VerticalLayoutGroup a ContentSizeFitter. Animácia vysunutia odvodzuje vzdialenosť od skutočnej šírky panelu.
- S4 vypĺňa `satisfactionText`, hviezdy a odmeny cez existujúce `S4FigmaResultsUI`, tracker a kalkulátor odmien.

## Chyby a opravy

| Nález | Oprava |
|---|---|
| Welcome Guests zmizol aj pri inom dôvode neinteraktívnosti, napríklad konci katalógu vĺn. | Rozhoduje Running; registrácia/odregistrácia udalosti a okamžité obnovenie po aktivácii. |
| MoveWorkerCentering používal LateUpdate, skrytý Upgrade ako zástupný stav a nulové referencie v základnom prefabe. | Explicitné `Refresh(bool)` volané z menu pri otvorení a zmene stavu, zachovaná obnova polohy, doplnené prefab referencie. |
| Otvorené menu neobnovovalo Upgrade pri zmene vlny. | Menu odoberá StateChanged; klik na Upgrade má aj priamu ochranu počas Running. |
| Saved BuildingSpot nemal priradený plusImage/plusSprite. | Priradené konkrétne Image objekty Icon v SampleScene, bez zmeny tlačidlových callbackov. |
| Farba staveniska sa prepočítavala každý frame; skrytie rendererov neobsluhovalo UI Canvas. | Farba reaguje na stav/aktiváciu; SetSpotActive zahrnie aj potomkov Canvas. |
| Nákup mohol dereferencovať chýbajúci WorkerRoster. | Guard s existujúcou vetvou zrušenia nákupu a refundácie. |
| Programový štart po poslednej vlne mohol pristúpiť k neexistujúcej definícii. | WaveManager kontroluje CanStartWave pred prípravou bežnej vlny. |
| Satisfaction bola vyriešená len scene override, základný S2 prefab stále obsahoval aktívnu sekciu/binder. | Sekcia vypnutá a komponent odstránený v zdrojovom prefabe. Samotný skript ostal zachovaný pre prípad iného použitia. |
| S2 mal šírku závislú od kombinácie stretch anchors a +368; ScrollArea bol pevne vysoký. | Stabilná šírka 820, ukotvenie vpravo, ScrollArea pod 100-jednotkovým headerom s 10-jednotkovým odstupom a spodným okrajom 20. |
| Debug overlaye boli predvolene zapnuté, DevDebugManager nemal produkčnú bránu. | Predvolene vypnutý hlavný development-only prepínač a napojenie všetkých nájdených overlayov. |

## Zmenené súbory a scény/prefaby

| Súbor | Dôvod zmeny |
|---|---|
| `Assets/Scripts/UI/WelcomeGuestsVisibility.cs` | Skrytie podľa wave state, bez LateUpdate. |
| `Assets/Scripts/UI/MoveWorkerCentering.cs` | Explicitné centrovanie/obnova podľa vlny, bez LateUpdate. |
| `Assets/Scripts/UI/BuildingActionMenuUI.cs` | Aktualizácia tlačidiel cez udalosti a ochrana Upgrade. |
| `Assets/Scripts/Buildings/BuildingSpot.cs` | Zachovanie manuálneho tintu, event refresh, Canvas viditeľnosť, WorkerRoster null guard. |
| `Assets/Scripts/Waves/WaveManager.cs` | Ochrana pred štartom mimo katalógu. |
| `Assets/Scripts/UI/DevDebugManager.cs` | Hlavný vývojársky prepínač a produkčná brána. |
| `Assets/Scripts/UI/FpsCounter.cs` | FPS a jeho skratky iba pri explicitnom vývojárskom opt-in; targetFrameRate zachovaný. |
| `Assets/UITouchResponseMeter.cs` | Overlay predvolene vypnutý; pri vypnutí sa nespúšťa pravidelné hľadanie tlačidiel. |
| `Assets/Scripts/Persistence/SaveRecoveryTestPanel.cs` | Launcher predvolene vypnutý a rešpektuje hlavnú debug bránu. Save systém sa nevypína. |
| `Assets/Prefabs/Panels/BuildingActionMenu.prefab` | Uložené tri referencie centrovania aj pre nové inštancie prefabu. |
| `Assets/Prefabs/Panels/S2_WaveNeedsPanel.prefab` | Rozmery, viewport, skrytie SatisfactionSection, odstránenie binder komponentu. |
| `Assets/Scenes/SampleScene.unity` | Dve plusImage referencie; odstránené konfliktné layout overrides a zastaraný removal binderu. Ostatné manuálne zmeny zachované. |
| `Assets/Editor/Sprint4ReviewTests.cs` a `.meta` | Izolované regresné testy a kontrola uložených assetov. |
| `SPRINT_4_REPORT.md` | Tento report. |

TopHUD Canvas v scéne používa Scale With Screen Size, referenciu 2400 × 1080 a match 0,5. Základný HUD prefab má 1920 × 1080. Šírka S2 je teraz 820 canvas jednotiek; pri referenčnom 20:9 je to približne 34,2 % šírky oproti 848 jednotkám manuálnej verzie. ScrollArea má šírku 794; existujúce šírky kariet a veľkosti textov sa nemenili. Bez renderovaného overenia nemožno tvrdiť, že pravá časť ostrova nie je zakrytá. Zasúvanie ostáva dostupné.

## Zdroje debug UI

| Viditeľný prvok | Zdroj | Riešenie |
|---|---|---|
| Live Satisfaction, TUNING | `DevDebugManager.OnGUI` | Brána DebugUIEnabled pred kreslením. |
| Save System (Drag), Save: ZAPNUTÉ, Zmazať Save | `DevDebugManager.DrawPersistenceWindow` | Rovnaká brána; skutočné ukladanie sa nemení. |
| UI RESPONSE TEST (ENGINE), UI TEST | `Assets/UITouchResponseMeter.cs`, runtime bootstrap a OnGUI | Predvolene off, navyše existujúce UNITY_EDITOR/DEVELOPMENT_BUILD podmienky. |
| Test uloženia | `SaveRecoveryTestPanel` a `GamePersistence.Ensure` | Launcher off; existujúci testovací nástroj a SAVE_RECOVERY_TEST definícia zachované. |
| FPS | `FpsCounter.OnGUI` / voliteľný TMP | Opt-in brána aj pre klávesu F a dotykové skratky. |

V Editore zapnúť `_DevDebugManager → Enable Development UI`, potom príslušné čiastkové prepínače. V development APK treba opt-in uložiť pred buildom. Test obnovy APK navyše potrebuje `SAVE_RECOVERY_TEST`. Produkčný build bez DEVELOPMENT_BUILD má DebugUIEnabled vždy false, aj keby bol Inspector prepínač omylom zapnutý. Existujúci `RecoveryTestBuild` používa BuildOptions.None; na viditeľný testovací panel v APK je teraz potrebný výslovný development build. Netreba zapínať DisableSaving na bežné testovanie UI.

## Kompilácia a testy

- DONE: samostatná Roslyn kompilácia runtime assembly s Unity referenciami a novými skriptmi; exit code 0.
- DONE: samostatná Roslyn kompilácia Editor assembly vrátane nových testov; exit code 0.
- DONE: runtime kompilácia s odstránenými UNITY_EDITOR a DEVELOPMENT_BUILD definíciami; exit code 0. Toto nie je Android/IL2CPP build.
- Varovania: existujúce zastarané FindObjectOfType/FindObjectsOfType, nepoužitá udalosť VipNeedServed; v produkčnej konfigurácii nepoužité vývojárske Inspector polia. Tieto varovania sa nemajú zamieňať za chyby kompilácie.
- Pôvodný batch pokus nemohol otvoriť projekt: UnityLockfile drží existujúci Editor. Jeho proces ani zámok nebol odstránený. Na testovanie bola vytvorená samostatná kópia Assets/Packages/ProjectSettings v `Temp/Sprint4Project`.
- DONE: Unity batch kompilácia a vykonanie všetkých desiatich sád v izolovanej kópii. **Celkový výsledok behu je neúspešný (exit code 1)** pre dve zlyhania v tabuľke nižšie; nie je to chyba C# kompilácie.
- DONE: statický scan 34 scén/prefabov bez duplicitných fileID a bez nerozpoznaných projektových/package script GUID. Osobitný GUID `0000000000000000e000000000000000` v IslandPalette je built-in referencia Unity; následná Unity kontrola všetkých prefabov prešla bez missing scripts.
- DONE: `git diff --check`, exit code 0. Zostávajú iba informačné upozornenia LF/CRLF pre pôvodné fontové/S5 súbory.
- NOT DONE: interaktívny Play Mode, vizuálne screenshoty/Game View, fyzické dotyky na telefóne, nový APK build a Android lifecycle testy. Batch bez grafiky tieto výsledky nenahrádza.

Príkaz pre samostatný testovací projekt: `Unity.exe -batchmode -nographics -quit -projectPath <testovacia-kópia> -executeMethod Sprint4ReviewTests.RunBatch -logFile <log>`.

| Vykonaná sada | Stav overenia | Skutočný výsledok |
|---|---|---|
| `Sprint4ReviewTests.VerifyBehaviour` | DONE | PASS: počiatočné/získané/minuté/obnovené Gems, Welcome Guests nezávislé od interactable, Running/Result/restore, opakovaný štart, hranice 3/6, sivý/bežný plus, blokovanie nákupu počas vlny, debug default off, centrovanie a 20 cyklov obnovy bez driftu. |
| `Sprint4ReviewTests.VerifyAssets` | DONE | PASS: všetky prefaby pod Assets bez missing scripts; SampleScene bez missing scripts; jeden Gems counter s TMP; referencie stavenísk a centrovania; žiadny konflikt LayoutGroup na rodičovi Move Worker; Satisfaction vypnutá a binder odstránený; S4 referencia zachovaná. Geometria S2 pre 2400×1080, 1600×720, 2340×1080, 2160×1080 a 1920×1080 prešla. |
| `GuestWaveVerification.VerifySession` | DONE | PASS: persistencia a spracovanie frontov vĺn. |
| `GameSaveVerification.VerifyStore` | DONE | PASS: round trip, backup, prerušený zápis, poškodený hlavný súbor, opakovaná obnova, neplatný stav a oba poškodené súbory. Iba izolované testovacie súbory. |
| `ProgressionVerification.VerifyLogic` | DONE | PASS: kalendár/čas, bottleneck, pauza, obnova, reset, Travel Blogger definícia. |
| `MaterialsPersistenceTests.Run` | DONE | PASS: 39 kontrol. |
| `VipGemsTests.Run` | DONE | PASS: 19 logic kontrol; následná Editor časť hlási 34 kontrol spolu v rámci tejto sady. |
| `Sprint3RegressionTests.Run` | DONE | PASS: 45 kontrol. |
| `WaveFeedbackTests.Run` | BLOCKED | FAIL: `GameTexts entry WaveFeedback_Positive`. Batch test nezískal očakávanú položku cez LocalizationSettings.StringDatabase. Samostatnou kontrolou boli v Shared Data aj GameTexts_en potvrdené všetky štyri WaveFeedback kľúče a anglické hodnoty. Inicializácia/načítanie lokalizácie v tomto testovacom režime ostáva nevyriešená; runtime lokalizáciu nemožno označiť za úspešne otestovanú. |
| `CoinsSpendingTests.Run` | BLOCKED | FAIL: `S9 balance 500`. Fixture `Spot()` vytvára iba BuildingInfo, ale ponechá `grantWorkerOnBuild=true`; existujúci guard správne odmietne prefab bez BuildingService. Tento guard je aj v HEAD pred review. Test tak neprejde k očakávanému odpočtu. Nejde o dôkaz chyby produkčných prefabov; sada potrebuje platný worker/service fixture alebo samostatnú konfiguráciu testu bez náboru. Produkčná ochrana nebola oslabená kvôli testu. |

Geometrické kontroly overujú šírku, pravý okraj, odstup pod headerom, spodný okraj a priestor pre existujúcu šírku kariet. **Neoverujú renderovanú čitateľnosť, reálny scroll dotykom, animáciu ani prekrytie budov.**

Lokálne dôkazy (Temp je ignorovaný Gitom): `Temp/Sprint4Isolated.log` – finálny beh, `Temp/Sprint4FirstRun.log` – prvý beh, `Temp/Sprint4StaticAudit.json`, `Temp/Sprint4Compile/Production.log`, `Temp/Sprint4Compile/Editor.log`. Počas prvého importu sa objavili aj upozornenia balíkov 2D tooling na dlhú vnorenú cestu a shader závislostí pri Null graphics zariadení; grafický/Android build sa týmto behom neoveril.

## Riziká a manuálne overenie v Unity

1. Pred ďalším ukladaním v už otvorenom Editore zosúladiť diskové zmeny s prípadnými neuloženými zmenami scény. Review pracoval s uloženými súbormi; obsah neuloženej scény nebol čítaný ani prepísaný.
2. Spustiť SampleScene s čistým testovacím save aj existujúcim save. Skontrolovať 0/obnovené Gems, získanie a minutie bez oneskorenia, zobrazenie 4–6 ciferných hodnôt a neprítomnosť druhej cenovky.
3. Medzi vlnami kliknúť Welcome Guests dvakrát rýchlo. Musí vzniknúť iba jedna vlna, tlačidlo musí úplne zmiznúť. Po konci a po restore Result musí byť späť; po poslednej vlne ostáva viditeľné, ale neinteraktívne podľa pôvodného HUD pravidla.
4. Počas Running obnoviť uloženie: Welcome Guests aj stavebné kliknutia nesmú byť aktívne. Overiť S2 a následný prechod/claim do S4.
5. Pred vlnami 3/6 kliknúť sivý Pool/Bungalow plus: S9 musí ukázať AREA LOCKED a odmietnuť nákup. Po dokončení príslušnej vlny overiť bežný plus, cenu, nedostatok mincí, jedno odpočítanie pri rýchlom dvojkliku a zmiznutie po kúpe. Reload nesmie opakovať cenu, nábor ani ResortValue.
6. Otvoriť menu budovy pred vlnou, počas vlny a pri jej skončení. Skontrolovať Upgrade, stred Move Worker a aspoň 20 cyklov otvorenia/zatvorenia. Otestovať tiež budovu na maximálnej úrovni a budovu bez worker slots.
7. V S2 postupne aktivovať všetky potreby, warning, recovering a Speed Up. Posúvať zoznam na úplný koniec; texty, progress a tlačidlá musia zostať čitateľné a klikateľné. Overiť slide, overlay aj opätovné otvorenie cez tab.
8. V S2 nesmie byť Satisfaction; v S4 musí zostať správne percento, hviezdy a odmena. Skontrolovať bežnú aj VIP vetvu.
9. S vypnutým debug opt-in nesmie byť žiadny uvedený overlay. Zapnutie opt-in musí sprístupniť nástroje; následné vypnutie ich musí skryť bez zmeny walletu, save nastavení alebo výpočtov spokojnosti.

## Android APK – checklist 20:9 a ďalšie rozmery

- [ ] Release APK bez Development Build: čistý štart aj pokračovanie uloženia, bez debug prvkov.
- [ ] 2400 × 1080 (20:9) a 1600 × 720 (20:9): celý TopHUD, hodnoty Gems, bezpečné okraje/notch.
- [ ] 2340 × 1080 (19,5:9), 2160 × 1080 (18:9), 1920 × 1080 (16:9), prípadne podporovaný tablet: čitateľnosť a prekrytie ostrova.
- [ ] Všetky budovy počas vlny: porovnať otvorené a zasunuté S2; potvrdiť, že požadované interakcie ostávajú dostupné.
- [ ] Scroll prstom vrátane poslednej karty, warningov a Speed Up; neúmyselné tapy cez skrytý panel/tlačidlo.
- [ ] Štart/koniec vlny, rýchly dvojklik, otvorené action menu pri zmene stavu.
- [ ] Nákup po vlnách 3 a 6, nedostatok mincí, zavretie/obnova aplikácie po kúpe.
- [ ] Home/resume a ukončenie procesu počas Running: obnovené Gems, stav UI, S4 a odmeny bez duplicity.
- [ ] Development APK s opt-in: debug nástroje fungujú; rovnaký serialized opt-in v release APK nič nezobrazí.

## Zostávajúce úlohy / tímové rozhodnutia

- Vizuálne schváliť S2 šírku a neprikrývanie budov; aktuálna úprava zachováva pevne navrhnuté karty, nie je potvrdeným finálnym mobilným dizajnom.
- Potvrdiť zoznam podporovaných pomerov strán a orientáciu. Aktuálne referencie a CameraWidthFit sú navrhnuté pre landscape.
- Ak sa základný TopHUD prefab používa samostatne mimo SampleScene, tím má rozhodnúť, či doň preniesť aj existujúce scene-only Gems rozšírenie.
- Nevykonávať automatický revert rozsiahlych fontových zmien ani S5 úprav; patria k vstupnej práci a vyžadujú samostatné rozhodnutie ich autora.
- Chýbal konkrétny odkaz na spomínaný PR. Lokálna kontrola nenašla potrebu druhého GemsHUDCounter; porovnanie s obsahom vzdialeného PR nebolo vykonané.
- Opraviť testovaciu prípravu CoinsSpending a inicializáciu lokalizácie pre WaveFeedback; pred uzavretím regresného gate zopakovať tieto dve sady. Ich pôvodné zlyhania nie sú v reporte skryté ani preklasifikované na PASS.

## Krátky komentár pre Jira

Sprint 4 skontrolovaný vrátane existujúcich manuálnych zmien. Opravené skrytie Welcome Guests podľa wave state, centrovanie Move Worker bez per-frame polling, uložené plusImage/prefab referencie, S2 satisfaction a layout overrides. Debug UI je predvolene vypnuté a v release konfigurácii blokované. Existujúci ResourceCounter už obsluhuje Gems; ceny, save/load, spokojnosť a odmeny zachované. Kompilácie aj obe nové Sprint 4 sady prešli. Celkovo 8/10 sád PASS; staršie WaveFeedback a CoinsSpending zlyhali na lokalizačnej inicializácii/testovacom fixture a zostávajú otvorené. Finálne vizuálne prijatie S2/TopHUD a Android 20:9 testy ešte treba vykonať. Bez commit/push.
