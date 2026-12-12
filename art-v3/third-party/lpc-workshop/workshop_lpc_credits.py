"""Generate the in-game attributions for the current LPC recipes."""

from pathlib import Path

PACK = Path(__file__).resolve().parent
NOTICE = PACK.parents[2] / "godot/Assets/Art/WorkshopLpc/CREDITS.txt"
LPC_SOURCE_LICENSES = {"OGA-BY 3.0", "CC BY-SA 3.0", "CC0 1.0"}

HEADER = """LPC 試玩角色素材署名 / Workshop character art credits

Artwork from the Liberated Pixel Cup and its contributor community.
Base source and revision
https://github.com/LiberatedPixelCup/Universal-LPC-Spritesheet-Character-Generator/tree/86a3719ee4a7e2e9fb27c7c152e29a741d3e930a
https://opengameart.org/content/lpc-collection

Abyssal Legacy derivative assembly
We layer and pad the native pixel cels into 192 × 192 cells, preserving their proportions in all four directions. The recipes follow the original tool pose sequences and use published LPC swatches for selected colors. Idle weapons and accessories can follow the neutral walk pose. Raised shields use integer shifts of the original shield cels.

Source permissions
OGA-BY 3.0 · https://static.opengameart.org/OGA-BY-3.0.txt
CC BY-SA 3.0 · https://creativecommons.org/licenses/by-sa/3.0/
CC0 1.0 · https://creativecommons.org/publicdomain/zero/1.0/

The source-layer ledger SELECTED_CREDITS.csv records exact authors, permissions and original links for each PNG. The Linux distribution includes it as Licenses/LPC-Workshop-Layers.csv.
"""


def values(rows, field):
    return sorted({value.strip() for row in rows for value in row[field].split(",") if value.strip()},
                  key=lambda value: (value.casefold(), value))


def sync_credits(roles, dependencies, ledger, *, check):
    sections = [HEADER]
    for role in roles:
        rows = [ledger[path] for path in dependencies[role["id"]]]
        licenses = values(rows, "selected_license")
        license_line = f"Source layers: {', '.join(licenses)}."
        if LPC_SOURCE_LICENSES.issuperset(licenses):
            composite_license = "CC BY-SA 3.0" if "CC BY-SA 3.0" in licenses else "OGA-BY 3.0"
            license_line = f"Composite: {composite_license}. {license_line}"
        sections.append("\n".join([
            f'{role["name_zh"]} / {role["name_en"]}',
            ", ".join(values(rows, "authors")),
            license_line,
            *values(rows, "original_urls"),
            "",
        ]))
    notice = "\n".join(sections)
    if check:
        if NOTICE.read_text(encoding="utf-8") != notice:
            raise ValueError(f"LPC credits differ from current recipes: {NOTICE}")
    else:
        NOTICE.write_text(notice, encoding="utf-8")
