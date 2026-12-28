# XHU Robocopy

Snabb och säker kopiering i Windows – ett modernt fönster i xhu-stil för `robocopy`, som redan finns i Windows.

![XHU Robocopy](docs/skarm.png)

## Ladda ner

Hämta **XHU-Robocopy.exe** under [Releases](../../releases). Ingen installation – dubbelklicka och kör.
Windows frågar om administratör (behövs för skyddade filer som `Windows.old`). Säger du nej startar den ändå,
och pillret **STARTA SOM ADMIN** uppe till höger startar om den med behörighet.

## Det här kan den

**Vad ska kopieras** – källa och mål med Bläddra eller dra och släpp. Visar disk, ledigt utrymme och filsystem.
Finns `C:\Windows.old` är den förvald som källa.

**Läge**
| | |
|---|---|
| Kopiera | Lägger till och uppdaterar. Raderar ingenting. |
| Spegla | Målet blir exakt som källan (`/MIR`). Frågar först. |
| Flytta | Kopierar och tar bort i källan (`/MOVE`). Frågar först. |

**Om filen redan finns i målet** (automatisk ersättning)
| | |
|---|---|
| Om den har ändrats | Standard – storlek eller datum skiljer sig |
| Bara om källan är nyare | `/XO` – nyare filer i målet behålls |
| Ersätt alltid | `/IS /IT` – skriver över allt |
| Ersätt aldrig | `/XC /XN /XO` – bara filer som saknas |

**Fler inställningar**
- *Prestanda:* backup-läge (`/B`, `/ZB`), återuppta (`/Z`), utan cache för stora filer (`/J`), samtidiga filer (`/MT` 1–128), försök igen (`/R`), väntetid (`/W`), skona nätverket (`/IPG`).
- *Innehåll:* tomma mappar (`/E`/`/S`), behörigheter (`/COPY:DATS`), ägare och granskning (`/COPYALL`), mappars datum (`/DCOPY:DAT`), hoppa över genvägsmappar (`/XJ`), symboliska länkar (`/SL`), dolda och systemfiler (`/XA:SH`), bara mappstrukturen, djup (`/LEV`).
- *Filter:* bara vissa filer, hoppa över filer (`/XF`) och mappar (`/XD`), ålder (`/MAXAGE`, `/MINAGE`) och storlek (`/MIN`, `/MAX`).
- *Efteråt:* öppna målet, ljud, stäng av datorn (med 60 s nedräkning), bevaka källan (`/MON /MOT`).

**Förlopp** – räknar först filerna, sedan procent, filer, data, hastighet med graf, tid kvar, tid gått, fel och vilken fil som kopieras just nu. **Pausa**, **Fortsätt** och **Stoppa** när som helst – starta igen så fortsätter den där den var.

**Testkörning** (`/L`) visar vad som skulle hända utan att kopiera något. **Kommandot** syns hela tiden och kan kopieras.
**Logg** med fliken *Bara fel*. Loggfiler sparas i `%LOCALAPPDATA%\XHU\Robocopy`.

**Profiler** – spara allt (källa, mål, läge, inställningar) under ett namn, t.ex. *Windows.old till USB*, och hämta med ett klick. Senaste valen kommer ihåg av sig själva.

![Inställningar](docs/installningar.png)

## Bygga själv

- Windows: `.\build.ps1` (använder kompilatorn som följer med Windows)
- Linux: `./build.sh` (kräver `mono-mcs` och `binutils-mingw-w64-x86-64`)
- `XHU-Robocopy.exe --demo` visar exempeldata för skärmbilder.

Skärmbilderna är tagna med exempeldata.
