"""Build matching Lily portraits for Godot and the design atlas from the source paintings."""
import json
from pathlib import Path
from PIL import Image, ImageOps

MOD = Path(__file__).resolve().parents[2]
WORKSPACE = MOD.parents[1]
PLAN = WORKSPACE / "策划/莉莉"
ATLAS = PLAN / "莉莉体系交互图谱工程"
ART = WORKSPACE / "artResources/Lily/cards"
DEST = MOD / "lily/images/packed/card_portraits/lily"

# Alignment along the excess image axis when cropping cinematic stills.
CENTERS = {
    "LilySurpriseStrike": (0.18, 0.5),
    "LilyRpg": (0.5, 0.18),
    "LilyBladeWard": (0.27, 0.5),
    "LilyFirstMeet": (0.85, 0.5),
    "LilyRefill": (0.31, 0.5),
    "LilyRunLilyRun": (0.85, 0.5),
    "LilyPanic": (0.72, 0.5),
    "LilyIMustLookAhead": (0.18, 0.5),
    "LilyOpulentRevival": (0.64, 0.5),
    "LilyTimeToWakeUp": (0.5, 0.75),
    "LilyThenCloseYourEyes": (0.5, 0.31),
    "LilyMassHeal": (0.46, 0.5),
    "LilyRestInEndlessLight": (0.21, 0.5),
    "LilyShiftTheDice": (0.55, 0.48),
    "LilyLowTideLingeringWhereYouAre": (0.62, 0.5),
    "LilyDiscarded": (0.22, 0.5),
}


def main():
    DEST.mkdir(parents=True, exist_ok=True)
    mapping = json.loads((PLAN / "lily卡牌遗物名称映射表.json").read_text(encoding="utf-8-sig"))
    index = ATLAS / "data/portraits.json"
    portraits = {}
    atlas_dest = ATLAS / "assets/portraits"
    atlas_dest.mkdir(parents=True, exist_ok=True)
    for card in mapping["卡牌"]:
        source = ART / card["卡面原图"]
        stem = card["内部ID"]
        ancient = card.get("卡面比例") == "先古"
        size = (606, 852) if ancient else (1024, 768)
        preview_size = (303, 426) if ancient else (400, 300)
        with Image.open(source) as original:
            image = ImageOps.exif_transpose(original).convert("RGB")
            if (image.height > image.width) != ancient:
                raise ValueError(f"Check card orientation for {stem}: {source}")
            painting = ImageOps.fit(image, size, method=Image.Resampling.LANCZOS,
                                    centering=CENTERS.get(stem, (0.5, 0.5)))
            painting.save(DEST / f"{stem}.webp", quality=94, method=5)
            painting.resize(preview_size, Image.Resampling.LANCZOS).save(
                atlas_dest / f"{stem}.webp", quality=85)
        portraits[stem] = stem
    index.write_text(json.dumps(portraits, ensure_ascii=False, indent=2) + "\n", encoding="utf8", newline="\n")
    print(f"{len(portraits)} portraits")


if __name__ == "__main__":
    main()
