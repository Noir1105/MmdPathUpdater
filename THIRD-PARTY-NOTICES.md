# Credits and third-party notices

MMD Path Updater does not include code from any of the projects below. They were used to learn and cross-check the `.pmm` and `.emm` file formats and how MMD and MME behave. Thank you to their authors.

If code from any of them is ever adapted, its copyright notice and license text will be added here and kept with the code.

Licenses were confirmed on GitHub on 2026-12-27.

## Software this tool supports

| Software | Author |
|---|---|
| MikuMikuDance (MMD) | 樋口優 (Yu Higuchi) |
| MikuMikuEffect (MME), and its readme | 舞力介入P |

## File-format references

| Project | Where | License | What it was used for |
|---|---|---|---|
| nanoem | https://github.com/hkrn/nanoem (`nanoem/ext/document.c`) | MIT (nanoem component) | Layout of `.pmm`, both old and current formats |
| Scallion | https://github.com/paralleltree/Scallion (`Scallion/Raw/Project.cs`) | MIT | Layout of `.pmm` in C# |
| pmm-editor (documentation) | https://github.com/hatoghx/pmm-editor | MIT | Written description of `.pmm` and `.emm`, MMD's file lookup order, survey of text encodings |
| mmd-anim | https://github.com/yohawing/mmd-anim (`crates/mmd-anim-format/src/pmm.rs`) | MIT | Writing a path slot in place |
| MikuDanceStudio | https://github.com/jstzwj/MikuDanceStudio (`third_party/mmeffect`) | MIT | How MME reads `.emm` (a reconstruction) |
| MikuMikuMethods | https://github.com/Inwerwm/MikuMikuMethods | MIT | `.emm` reader and writer in C# |
| mmd-mcp | https://github.com/BeamManP/mmd-mcp (`src/mmd_mcp/effects.py`) | MIT-0 | Changing only the value bytes of an `.emm` |
| mmd-preflight | https://github.com/Elaistra/mmd-preflight | MIT | Evidence on `.emm` text encodings |
| CreditListGenerator | https://github.com/hyyisasleep/CreditListGenerator | none stated | Evidence on `.emm` text encodings |

Note on nanoem: the repository holds several components under different licenses. The file consulted states: "This file is part of nanoem component and it's licensed under MIT license."

## Prior art

Tools that solve the same or a neighbouring problem, and that shaped this design.

| Tool | Author / where | Notes |
|---|---|---|
| PmmFileManager | https://github.com/hatoghx/PmmFileManager (MIT) | Re-links a folder prefix in `.pmm` and `.emm` |
| pmm_fixer | https://github.com/yryo-1969/pmm_fixer (MIT) | Finds moved files by name |
| ReplacePathPMM (PMMパス書換ツール) | MogMogEatingNow | Excel-based path rewriting |
| pmmConverter | 柊ゲオルク | Early path rewriting tool |
| PmmSplitter | 極北P | PMD Editor plug-in |
| Pmm Path Manager | 派戸 | Path rewriting for MMD 9.32 |
| MMD Credit Helper | ぺんぎん | Read-only listing of the files a project uses |
| PMMLookupper | LNSEAB | Read-only listing of the files a project uses |

## Software this tool works together with

| Software | Author / where | Notes |
|---|---|---|
| MMD Credit Manager | もも (https://seiga.nicovideo.jp/seiga/im10632365) | Keeps authors and IDs of assets for credit lists. After a move, its `.mcmp` files are brought up to date, which can be turned off; its `DataBase.xml` only if the user asks for it. The formats were learned from its readme, which allows editing the database by hand, and from files it had written. Neither the software nor any file of it is included here. |

## Public sample files examined

Example `.pmm` and `.emm` files in these public repositories were read to confirm the formats. None of them is included here.

- https://github.com/trungpq163/MikuMikuDanceE_v932x64
- https://github.com/croakfang/UmaMusumeMME
- https://github.com/primerL/poem_learning_platform
