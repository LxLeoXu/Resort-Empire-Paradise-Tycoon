# Sprint 4 – integračný report

Dátum: 5. 12. 2026. Projekt Resort-Empire-Paradise-Tycoon, Unity 6000.3.26f1.

## Výsledok

Integrácia developu do `feature/sprint-4-ui` je vyriešená a pripravená v stagingu na kontrolu kolegom. **Merge commit nebol vytvorený.** Feature nebola zlúčená do developu, nič nebolo pushnuté. Obe požadované stash zálohy aj záložná vetva zostali zachované a stash sa znovu neaplikoval.

Finálny Unity Edit Mode batch beh: **11/11 úspešných sád, exit code 0**, bez zaznamenanej výnimky. Samostatná runtime, Editor aj produkčná C# kompilácia: **exit code 0**. Samostatný dodatočný automatický Play Mode scenár GameResumeVerification zostal BLOCKED (podrobnosti nižšie). Toto nie je potvrdenie interaktívneho Play Mode ani Android APK testovania.

Tento report aktualizuje výsledky predintegračného `SPRINT_4_REPORT.md`. Jeho historický údaj 8/10 a dve zlyhania už neopisujú finálny integračný beh. Pôvodný report zostal zachovaný ako záznam predchádzajúceho auditu.

## Git pred integráciou a po nej

| Položka | Overený stav |
|---|---|
| Pôvodný spoločný develop základ | `85d200ea73c29f51a5da3cf354159217267517e4` |
| Checkpoint, HEAD feature | `46f03e46f825d115c342a9767292d5d9ea104280` |
| Správa checkpointu | `feat(sprint-4): checkpoint wave UI and debug visibility fixes` |
| Aktualizovaný develop, origin/develop, MERGE_HEAD | `5be8104c7460b612d8dba39c3282a91139418dbf` |
| Záložná vetva | `backup/sprint-4-before-develop-merge` → `46f03e46f825d115c342a9767292d5d9ea104280` |
| Pôvodná stash záloha | `8b8a89f6b0adcba46f1ff3a808c04ee586272013`, `BACKUP Sprint 4 before develop integration` |
| Nesúvisiace lokálne zmeny | `cf4bf2c6a411ba772e0e7235ea11dceafadf4125`, `BACKUP Sprint 4 unrelated local changes before integration` |

Checkpoint obsahuje iba schválených 17 staged súborov. Následne sa odložili zostávajúce štyri zmenené súbory: oba fonty Rubik, S5 prefab a nesúvisiace overrides SampleScene. Pracovný strom bol pred prepínaním vetiev čistý. Fonty a S5 v aktuálnom stagingu pochádzajú z developu, nie z opätovne aplikovanej stash zálohy.

Bol vykonaný nový fetch origin a `git merge --ff-only origin/develop` na lokálnom develope. Pri vykonaní už develop ukazoval na `5be8104`, preto príkaz oznámil „Already up to date“; nebol naň vytvorený nový commit. Na feature sa vykonal `git merge --no-ff --no-commit develop`. Pri pokračovaní sa existujúci merge nereštartoval ani neabortoval.

Pri obnovení práce bola SampleScene v indexe stále `UU`, hoci diskový súbor už obsahoval pripravené riešenie bez markerov. Riešenie bolo opätovne porovnané s oboma stranami, overené a pridané do indexu. Finálne `git ls-files -u` je prázdne. HEAD, MERGE_HEAD a všetky vyššie uvedené zálohy ostali na uvedených hashoch. Finálny staging obsahuje 57 súborov vrátane tohto reportu. Pracovný strom po stagingu nemá unstaged zmeny; zámerne obsahuje staged integračné zmeny a otvorený merge.

## Skutočné konflikty a ich riešenie

Jediný textový konflikt vznikol v `Assets/Scenes/SampleScene.unity`, v troch oblastiach. `BuildingActionMenu.prefab` sa zlúčil automaticky; napriek tomu bol skontrolovaný sémanticky. Fonty ani S5 tentoraz konflikt nemali, pretože nesúvisiace lokálne zmeny boli vopred odložené.

1. **Nahradená inštancia BuildingActionMenu.** Develop odstránil starú inštanciu `472668772` a zaviedol `847375543`. Zachovaná bola nová inštancia so svojimi prepojeniami na WaveManager `2005698306`, S5 `1550123464` a nový S3 `1346250400`. Stará inštancia ani jej osirelé stripped RectTransform objekty `985361086` a `1841711013` sa neduplikovali. Na novú inštanciu sa prenieslo potrebné počiatočné `m_IsActive: 0` zo Sprintu 4.
2. **Welcome Guests oproti novému menu.** Zachované boli oba nezávislé prírastky: nové menu z developu aj Sprint 4 objekty `955049378`, `955049385`, `955049386` s `WelcomeGuestsVisibility` a CanvasGroup. Príslušné added-component odkazy na HUD zostali platné.
3. **Starý menu objekt oproti novému S3.** Nepotrebný starý stripped objekt `1306172036` bol nahradený upstream objektmi S3 `1346250398`, `1346250400`, `1346250401`, `1346250402`, vrátane Canvas a raycastera.

Neuskutočnil sa výber celej scény „ours/theirs“. Všetky fileID objektov prítomných v develop verzii SampleScene sú aj v výsledku. Rozdiel výslednej scény voči developu je obmedzený na Sprint 4: plus Image referencie/farby, Welcome Guests, počiatočné skrytie menu a S2 overrides.

**BuildingActionMenu.prefab:** rozdiel voči developu je iba pridaný `MoveWorkerCentering` s platnými referenciami na panel, Move Worker a Upgrade. Upstream obsah vrátane pôvodných UI prepojení zostal zachovaný. Unity test potvrdil platnosť referencií, absenciu konfliktu rodičovského LayoutGroup a 20 cyklov centrovania/obnovy bez driftu. Scéna používa novú upstream inštanciu tohto prefabu, nie staré scene overrides centrovania.

UnityYAMLMerge je nainštalovaný, ale nebol použitý: konflikt zahŕňal sémantickú výmenu inštancie a bol vyriešený po objektoch a overený v Unity.

## Zachovaná funkcionalita developu

- **Manažéri a S3:** ManagerCatalog, nábor iba mimo aktívnej vlny, jednorazová platba, rýchlostný násobok, badge a nové staff karty. StaffAndNeedCardTests overuje aj zákaz náboru počas dobiehania vlny, cenu a legacy default uloženia manažéra.
- **WorkerRoster a špecialisti:** nábor Butler/Captain, ich stav, limity worker slots, presuny a obnova pracovníkov ostali upstream implementáciou. Neboli vrátené odstránené polia starých worker dát.
- **S5/S6:** aktuálny UpgradeModalUI, špecialistické tlačidlá, nové rozloženie a upstream opravy otvárania okien zostali zachované. Neobnovil sa starý S5 zo stash. Otváranie a klikateľnosť S6 treba ešte vizuálne potvrdiť v Play Mode.
- **S7 a VIP:** nové VIP row/board prefaby, podmienky VIP hostí, Travel Blogger a príslušné riadenie zostali bez integračných zásahov. VipGemsTests a Sprint3RegressionTests prešli; celý vizuálny VIP priechod vyžaduje manuálnu kontrolu.
- **Live wave feedback a S2:** zachované NeedCardStatus, priority NoWorker/Full/Recovering, živá sťažnosť podľa aktuálneho radu, lokalizované názvy a prechod Satisfied. StaffAndNeedCardTests overuje karty aj zmenu sťažnosti pri vyprázdnení radu. Odstránenie Satisfaction z S2 neodstránilo tento feedback.
- **Persistencia:** zachované `hasManager`, RestoreManager, legacy default, mapovanie workerov podľa buildingId a rešpektovanie slotov, špecialisti a queue/wave dáta. Prešli relevantné save, resources, wave a regression testy. Plný restart aplikácie s produkčným save sa nevykonal.

Porovnanie všetkých incoming súborov s developom potvrdilo rozdiel len v troch z nich: SampleScene, BuildingActionMenu prefab a test StaffAndNeedCardTests. Ostatné incoming súbory sú obsahovo totožné s developom (pri textových súboroch po normalizácii CRLF/LF).

## Opravy testov

- **WaveFeedbackTests:** pôvodné zlyhanie `GameTexts entry WaveFeedback_Positive` súviselo s neurčeným locale/inicializáciou testu. Nový Editor-only `EnglishLocalizationTestScope` vyberie reálny English locale asset, počká na inicializáciu a skutočnú tabuľku GameTexts a pri ukončení obnoví predchádzajúci locale. Texty ani tabuľky sa nestubujú a assertions zostali zachované. Rovnakú prípravu používajú StaffAndNeedCardTests a CoinsSpendingTests, ktoré očakávajú anglické texty.
- **CoinsSpendingTests:** pôvodný S9 fixture nemal BuildingService, hoci nákup požadoval pridelenie pracovníka. Doplnená bola skutočná služba a izolovaný, sledovaný WorkerRoster, s obnovou pôvodnej singleton referencie. `grantWorkerOnBuild` aj produkčné kontroly ostali zapnuté. Kontroly zostatkov, reentrancy, jednej platby, ostatných mien a HUD sa neoslabili.
- Prvý integračný beh po tejto oprave ešte odhalil závislosť affordability textu od locale a neodhlásené eventy po neúspešnej assertion. Cleanup teraz vyvažuje ručne volané OnEnable cez OnDisable aj pri zlyhaní. Finálny beh už nemá MissingReferenceException.
- Sprint4ReviewTests.RunBatch navyše spúšťa upstream StaffAndNeedCardTests. Žiadny produkčný nákupný guard sa kvôli testom nemenil.

## Akceptačné kritériá Sprintu 4

| Kritérium | Stav a dôkaz |
|---|---|
| Gems v TopHUD, okamžité zmeny | DONE pre automatické overenie: jeden counter, ResourceType.Gems, TMP referencia, počiatočná hodnota, earn/spend/restore. Vizuálny 20:9 HUD: IMPLEMENTED – NEEDS TESTING. |
| Welcome Guests skryté počas vlny | DONE pre Running/Result, restore, re-enable, nezávislosť od interactable a odmietnutie druhého štartu. Fyzické kliknutie: manuálne. |
| Move Worker vycentrované počas vlny | DONE pre referencie, geometriu a 20 cyklov bez driftu; event-driven aktualizácia ostala. Prechod stavu s otvoreným menu: manuálne. |
| Sivý klikateľný zamknutý plus | DONE pre farbu a prahy 3/6. Kontrola kódu potvrdila, že farba nevypína klikateľnosť medzi vlnami a OpenS9 nezamieta locked stav. Reálny tap a AREA LOCKED: IMPLEMENTED – NEEDS TESTING. |
| Normálny plus po odomknutí | DONE pre automatické kontroly obnovy farby pri oboch prahoch. |
| Plus po nákupe zmizne | Nákup a occupied/spawn stav prešli CoinsSpendingTests; kód pri úspechu deaktivuje celý spot. Vizuálne zmiznutie a reload: IMPLEMENTED – NEEDS TESTING. |
| Satisfaction mimo S2, zachované S4 | DONE pre skrytie sekcie, odstránenie bindera, S4 TMP referenciu a zachovanie reward logiky. Renderovaný priechod: manuálne. |
| S2 čitateľnosť a responzivita | PARTIALLY DONE: geometria a scroll referencie prešli na 2400×1080, 1600×720, 2340×1080, 2160×1080, 1920×1080. Čitateľnosť, dotykový scroll a nezakrývanie ostrova neboli vizuálne overené. |
| Debug default off a blokovanie v produkcii | DONE pre default-off test, kontrolu compile guardov a produkčnú C# kompiláciu; explicitný opt-in ostáva iba pre vývoj. Skutočný release APK: IMPLEMENTED – NEEDS TESTING. |

## Skutočne vykonané testy a kompilácia

Porovnanie zdrojov s testovacou kópiou potvrdilo zhodu skriptov a scén/prefabov. Unity v izolovanej kópii počas importu/testov aktualizovalo tri dynamické fontové assety; tieto generované zmeny neboli kopírované späť do projektu.

Testy bežali v izolovanej kópii `Temp/Sprint4Project`, aby nezasiahli do otvoreného hlavného Editora. Príkaz: `Unity.exe -batchmode -nographics -quit -projectPath <kópia> -executeMethod Sprint4ReviewTests.RunBatch -logFile <log>`.

| Sada | Finálny výsledok |
|---|---|
| WaveFeedbackTests.Run | PASS, 35 kontrol |
| GuestWaveVerification.VerifySession | PASS, fronty všetkých 8 vĺn, prázdna vlna, návrat na loď a rozlíšenie travelling/queued/serving |
| GameSaveVerification.VerifyStore | PASS, round trip, backup, prerušený zápis, poškodené súbory, opakovaná obnova a neplatný stav |
| ProgressionVerification.VerifyLogic | PASS |
| MaterialsPersistenceTests.Run | PASS |
| CoinsSpendingTests.Run | PASS, 49 kontrol |
| VipGemsTests.Run | PASS, 19 logic; Editor časť hlási 34 spolu |
| Sprint3RegressionTests.Run | PASS, 45 kontrol |
| StaffAndNeedCardTests.Run | PASS |
| Sprint4ReviewTests.VerifyBehaviour | PASS |
| Sprint4ReviewTests.VerifyAssets | PASS; obe Sprint4 časti spolu 129 kontrol |

Edit Mode Unity beh skončil návratovým kódom 0; finálny log obsahuje 11 SUITE PASS a žiadnu výnimku. Historický prvý integračný log so zlyhaním je zachovaný, nie prezentovaný ako úspešný beh.

### Dodatočný GameResumeVerification.Begin

**BLOCKED – pokus vykonaný, úspech nepotvrdený.** V samostatnom batch procese bez grafiky sa načítala integrovaná SampleScene a spustil Play Mode s oddeleným `GamePersistence.SaveDirectoryOverride` pod Temp. Pomocný launcher bol iba v izolovanej testovacej kópii, nie v stagingu. Log `Temp/Sprint4Integration/Unity-resume.log` zaznamenal `ArgumentOutOfRangeException` v internom `UnityEditor.Search.SearchDatabase.EnumerateAll` pri indexovaní. Neobjavil sa žiadny finálny PASS tohto scenára a beh prestal postupovať. Ani 300-sekundový watchdog v Editor update neukončil proces; príčina zastavenia nebola úplne izolovaná, nemožno ju vydávať za dokázanú hernú chybu ani za úspech.

Po limite bol overený command line a ukončený iba nami spustený izolovaný Unity proces PID 57044. Hlavný Editor nebol ukončený. Tento pokus **nemá úspešný návratový kód** a nie je zahrnutý do 11/11 Edit Mode sád. Kompletný pause/restart/scene recovery scenár treba úspešne dokončiť v bežnom Unity Editore pred plným potvrdením regresného testovania. Produkčný save nebol týmto scenárom úmyselne načítaný ani prepísaný; bežiaci vývojársky touch meter hlásil svoj obvyklý CSV výstup, čo nie je herný save.

| Kompilácia | Výsledok |
|---|---|
| Runtime assembly s Unity referenciami | exit 0, 0 chýb; 10× CS0618, 1× CS0067 |
| Editor assembly vrátane opravených testov | exit 0, 0 chýb, 0 varovaní |
| Produkčná runtime konfigurácia bez UNITY_EDITOR* a DEVELOPMENT_BUILD | exit 0, 0 chýb; navyše 3× CS0414 pre debug polia |

Použité boli aktuálne Unity-generated response files z integrovanej kópie. Zostávajú zastarané FindObjectOfType/FindObjectsOfType a nepoužitá udalosť/polia. Produkčná kontrola je C# compilation check s Unity referenciami, **nie Android/IL2CPP build ani test vykresľovania**.

## Integrita a diff kontroly

- Unity načítalo SampleScene a všetkých 30 prefabov; automatická kontrola nenašla missing scripts. Overené boli potrebné Sprint 4 Inspector referencie vrátane TMP, stavebných prefabov a centrovania.
- Statická kontrola hlavnej scény a prefabov: 31 súborov, 1 129 GUID referencií, bez duplicitných fileID, dangling lokálnych fileID, nerozpoznaných GUID či duplicitných Assets GUID. Všetky upstream scene object IDs zachované.
- Rozšírený scan všetkých 5 scén a 30 prefabov (35 súborov): bez duplicitných alebo dangling lokálnych fileID; 1 267 GUID referencií. Nájdené dva chýbajúce GUID iba v starých `Assets/_Recovery/0.unity` a `Assets/_Recovery/0 (1).unity`, ktoré nie sú build scénami. Archívne recovery scény sa nemenili.
- Rozšírená kontrola 930 externých YAML fileID odkázala na 108 kandidátov, ktoré samotné porovnanie deklarácií nedokáže uzavrieť: zahŕňajú zdedené objekty S7 prefab variantu a staré overrides odstránených prvkov Canvas/S9 (v recovery aj S4/S5). Všetky kandidáty SampleScene už existujú v develope. Nejde o nové dangling lokálne referencie po merge; celoplošné tvrdenie „všetky externé fileID bez chyby“ sa preto nerobí. Hlavná scéna a prefaby prešli načítaním v Unity a kontrolou potrebných referencií.
- Žiadne zostávajúce merge markery v kontrolovaných C#, Unity YAML, meta a projektových súboroch.
- `git diff --check`: exit 0 po stagingu.
- `git diff develop --check`: exit 0; vlastné integračné a Sprint 4 rozdiely neobsahujú whitespace chyby.
- `git diff --cached --check`: **exit 2, 147 trailing-whitespace upozornení** prevzatých z developu v Unity YAML/meta. Nejde o konflikty ani chyby serializácie. Nesúvisiace upstream súbory neboli plošne preformátované. Táto kontrola sa neoznačuje ako PASS.

Lokálne dôkazy sú v ignorovanom `Temp/Sprint4Integration`: `Unity-final.log`, historický `Unity.log`, `Runtime-compile.log`, `Editor-compile.log`, `Production-compile.log`, response files, `serialization.json`, `diff-check.txt`, `cached-check.txt`, `develop-check.txt` a pôvodný `scene-conflicted.txt`. Testy nevykonávali zápisy do hráčovho produkčného save.

## Zostávajúce riziká a pripravenosť

Nie je známa nevyriešená chyba kompilácie ani zlyhávajúca sada finálneho Edit Mode behu. Dodatočný GameResumeVerification sa však nedokončil a ostáva BLOCKED. Textové konflikty sú vyriešené. **Integrácia je pripravená v stagingu na kontrolu kolegom, ale nemá úplný testovací sign-off.** Pred schválením merge commitu odporúčam dokončiť zablokovaný GameResumeVerification a manuálne kontroly; kolega musí posúdiť aj uvedené whitespace a historické referenčné upozornenia. Celkové vizuálne/Android prijatie Sprintu 4 ešte nie je DONE.

Existujúce chýbajúce GUID archívnych recovery scén a staré prefab overrides sú evidované vyššie; ich upratovanie nie je súčasťou tejto integrácie.

Neoverené zostávajú grafické správanie a prekrytie ostrova, dotyky, Android lifecycle, plné načítanie reálneho starého save v hre a kompletné S6/S7/VIP používateľské priechody. Statické a Edit Mode testy tieto scenáre nenahrádzajú. Už otvorený Editor môže mať neuloženú scénu; pred jej uložením treba zosúladiť stav s aktuálnymi diskovými zmenami. Stash zálohy neaplikovať automaticky cez výslednú integráciu.

## Manuálny Unity checklist

- [ ] Kolega skontroluje staged diff, predovšetkým SampleScene, nové S3/S5 prepojenia a BuildingActionMenu; potvrdí merge commit.
- [ ] Otvoriť aktuálnu SampleScene bez prepísania diskových zmien starou neuloženou scénou. Console bez nových chýb.
- [ ] Spustiť `Tools/Save Game/Verify pause and scene restart` v Unity a úspešne dokončiť GameResumeVerification; automatický headless pokus nenahrádza jeho úspešný výsledok.
- [ ] Nová hra a starý testovací save: Gems, manažéri, špecialisti, worker slots, VIP, nákupy a fronty sa obnovia bez duplicitných odmien/platieb.
- [ ] Dvojklik Welcome Guests vytvorí jednu vlnu; počas Running je tlačidlo neviditeľné a neblokuje input. Po konci/restore sa správne vráti.
- [ ] Pool pred/po vlne 3 a Bungalow pred/po vlne 6: sivý klikateľný plus, AREA LOCKED, normálna farba/cena, nedostatok mincí, jeden nákup, skrytie plusu aj po reloade.
- [ ] Menu pred/počas/po vlne, max-level budova, 20 otvorení/zatvorení: Upgrade pravidlá, Move Worker stred a návrat bez driftu.
- [ ] S3 hiring managera mimo vlny, zákaz počas vlny, cena iba raz; worker presuny a následné uloženie/načítanie.
- [ ] S5 upgrade a špecialisti; S6 opakované otváranie; S7 požiadavky a kompletný VIP pobyt/odmena.
- [ ] S2 všetky potreby, aktuálne sťažnosti, NoWorker/Full/Recovering, progress, Speed Up, scroll na koniec a slide. Žiadna Satisfaction v S2; správna Satisfaction/hviezdy/odmena v S4.
- [ ] Debug vypnutý: žiadne Live Satisfaction, UI RESPONSE TEST, Save System, Save ZAPNUTÉ, Zmazať Save, TUNING, Test uloženia, UI TEST. Vývojársky opt-in nástroje zapne/vypne bez zmeny herných systémov.

## Android APK 20:9 checklist

- [ ] Vytvoriť a nainštalovať release APK bez Development Build; overiť čistý štart aj pokračovanie uloženia.
- [ ] 2400×1080 a 1600×720: TopHUD vrátane veľkých Gems hodnôt, safe area/notch, S2 čitateľnosť a dostupnosť budov.
- [ ] Porovnať 19,5:9, 18:9 a 16:9; skontrolovať koniec scrollu, warningy, progress a Speed Up.
- [ ] Otestovať fyzické tapy, rýchly dvojtap, skryté tlačidlá/raycasty, štart/koniec vlny a menu otvorené pri zmene stavu.
- [ ] Home/resume a ukončenie procesu počas Running aj po kúpe: žiadna duplicitná cena, nábor, VIP/Gems odmena; správny obnovený UI stav.
- [ ] Release musí blokovať debug aj pri serializovanom opt-in. Vývojársky APK smie nástroje zobraziť iba explicitne.


## Súbory checkpointu (17)

- `Assets/Editor/Sprint4ReviewTests.cs`
- `Assets/Editor/Sprint4ReviewTests.cs.meta`
- `Assets/Prefabs/Panels/BuildingActionMenu.prefab`
- `Assets/Prefabs/Panels/S2_WaveNeedsPanel.prefab`
- `Assets/Scenes/SampleScene.unity`
- `Assets/Scripts/Buildings/BuildingSpot.cs`
- `Assets/Scripts/Persistence/SaveRecoveryTestPanel.cs`
- `Assets/Scripts/UI/BuildingActionMenuUI.cs`
- `Assets/Scripts/UI/DevDebugManager.cs`
- `Assets/Scripts/UI/FpsCounter.cs`
- `Assets/Scripts/UI/MoveWorkerCentering.cs`
- `Assets/Scripts/UI/MoveWorkerCentering.cs.meta`
- `Assets/Scripts/UI/WelcomeGuestsVisibility.cs`
- `Assets/Scripts/UI/WelcomeGuestsVisibility.cs.meta`
- `Assets/Scripts/Waves/WaveManager.cs`
- `Assets/UITouchResponseMeter.cs`
- `SPRINT_4_REPORT.md`

## Súbory aktuálnej integrácie

Cielené dokončovacie zmeny: SampleScene (riešenie konfliktov); CoinsSpendingTests, WaveFeedbackTests a StaffAndNeedCardTests (izolácia/príprava); EnglishLocalizationTestScope + meta (reálny English locale); Sprint4ReviewTests (zaradenie upstream sady); tento report. Ostatné položky nižšie sú prijaté upstream zmeny; BuildingActionMenu navyše zachováva checkpoint komponent centrovania.

- `Assets/Art/UI/S3/BuildingCardBackground(1).png`
- `Assets/Art/UI/S3/BuildingCardBackground(1).png.meta`
- `Assets/Art/UI/S3/ManagerBadge(1) 1.png`
- `Assets/Art/UI/S3/ManagerBadge(1) 1.png.meta`
- `Assets/Art/UI/S3/ManagerBadge(1).png`
- `Assets/Art/UI/S3/ManagerBadge(1).png.meta`
- `Assets/Art/UI/S3/VacantWorker.png`
- `Assets/Art/UI/S3/VacantWorker.png.meta`
- `Assets/Art/UI/S5/HireSpecialistButton-cutout.png`
- `Assets/Art/UI/S5/HireSpecialistButton-cutout.png.meta`
- `Assets/Data/VIP/TravelBlogger.asset`
- `Assets/Editor/CoinsSpendingTests.cs`
- `Assets/Editor/EnglishLocalizationTestScope.cs`
- `Assets/Editor/EnglishLocalizationTestScope.cs.meta`
- `Assets/Editor/Sprint4ReviewTests.cs`
- `Assets/Editor/StaffAndNeedCardTests.cs`
- `Assets/Editor/StaffAndNeedCardTests.cs.meta`
- `Assets/Editor/WaveFeedbackTests.cs`
- `Assets/Fonts/Rubik-Bold SDF.asset`
- `Assets/Fonts/Rubik-SemiBold SDF.asset`
- `Assets/Localization/GameTexts Shared Data.asset`
- `Assets/Localization/GameTexts_en.asset`
- `Assets/Prefabs/Panels/BuildingActionMenu.prefab`
- `Assets/Prefabs/Panels/S3_AssignStaff.prefab`
- `Assets/Prefabs/Panels/S3_AssignStaff.prefab.meta`
- `Assets/Prefabs/Panels/S3_BuildingCard.prefab`
- `Assets/Prefabs/Panels/S3_BuildingCard.prefab.meta`
- `Assets/Prefabs/Panels/S4_FigmaPanel.prefab`
- `Assets/Prefabs/Panels/S5_UpgradeModal.prefab`
- `Assets/Prefabs/Panels/S7_VIPRow.prefab`
- `Assets/Prefabs/Panels/S7_VipRequestBoard Variant.prefab`
- `Assets/Resources/ManagerCatalog.asset`
- `Assets/Resources/ManagerCatalog.asset.meta`
- `Assets/Scenes/SampleScene.unity`
- `Assets/Scripts/Buildings/BuildingService.cs`
- `Assets/Scripts/People/ManagerCatalog.cs`
- `Assets/Scripts/People/ManagerCatalog.cs.meta`
- `Assets/Scripts/People/VipGuestCardUI.cs`
- `Assets/Scripts/People/VipGuestController.cs`
- `Assets/Scripts/People/VipGuestDefinition.cs`
- `Assets/Scripts/People/VipStayResult.cs`
- `Assets/Scripts/People/WorkerRoster.cs`
- `Assets/Scripts/Persistence/GamePersistence.cs`
- `Assets/Scripts/Persistence/GameState.cs`
- `Assets/Scripts/Persistence/GameStateAdapters.cs`
- `Assets/Scripts/UI/NeedCardUI.cs`
- `Assets/Scripts/UI/S7_VIPRowUI.cs`
- `Assets/Scripts/UI/S7_VipRequestBoardUI.cs`
- `Assets/Scripts/UI/UpgradeModalUI.cs`
- `Assets/Scripts/UI/WaveNeedsPanel.cs`
- `Assets/Scripts/UI/WorkerAssignUI.cs`
- `Assets/Scripts/UI/WorkerCardUI.cs`
- `Assets/Scripts/Waves/SuddenRushController.cs`
- `Assets/Scripts/Waves/WaveBottlenecks.cs`
- `Assets/Scripts/Waves/WaveSessionFeedback.cs`
- `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset`
- `SPRINT_4_INTEGRATION_REPORT.md`
