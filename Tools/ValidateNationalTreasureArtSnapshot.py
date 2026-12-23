"""Read-only identity/source/alpha QA; writes only its validation report."""
import hashlib
import json
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent

def read(relative):
    return json.loads((ROOT / relative).read_text(encoding="utf-8-sig"))

catalog = read("Assets/_Project/Resources/Collectibles/NationalTreasureCatalog.json")
manifest = read("Assets/_Project/Resources/Collectibles/NationalTreasureArtManifest.json")
review = read("Reports/NationalTreasureArtReview_v1.json")
prompts = read("Reports/NationalTreasureArtPrompts_v1.json")
substitute_file = ROOT / "Reports/NationalTreasureArtBatch_X_2026-10-08.json"
substitutes = {r["id"]: r for r in read("Reports/NationalTreasureArtBatch_X_2026-10-08.json")["entries"]} if substitute_file.exists() else {}
originals = {row["id"]: row for row in catalog["entries"]}
errors = []
assets = []
seen = set()
if len(originals) != 353 or catalog["includesImages"]:
    errors.append("The original text-only catalog must retain 353 unique IDs.")
if [r["id"] for r in manifest["entries"]] != [r["id"] for r in catalog["entries"]]:
    errors.append("Manifest identity/order does not match the original catalog.")
for row in manifest["entries"]:
    if row["status"] != "reviewed":
        if row["resourcePath"]:
            errors.append(row["id"] + ": unapproved art has a runtime path")
        continue
    identity = row["id"]
    if identity in seen or identity not in review["reviewedIds"]:
        errors.append(identity + ": missing/duplicate approval")
    seen.add(identity)
    if row["officialName"] != originals[identity]["officialName"]:
        errors.append(identity + ": official name changed")
    if row.get("artKind") == "feature-based-substitute":
        substitute = substitutes.get(identity, {})
        if (row["licenseCode"] != "ORIGINAL" or not row.get("userAuthorizedSubstitute")
                or not row.get("independentCreationConfirmed") or row["imageUrl"] or row["photoSourcePage"]
                or row["sourcePage"] != originals[identity]["sourceUrl"]
                or substitute.get("status") != "reviewed" or substitute.get("referencePaths")
                or substitute.get("restrictedPhotosUsed") or not substitute.get("userAuthorizedSubstitute")
                or substitute.get("sourcePage") != row["sourcePage"]):
            errors.append(identity + ": invalid independent-substitute provenance")
    else:
        if row["licenseCode"] not in {"A", "E", "A/F", "E/F", "PD-Art"}:
            errors.append(identity + ": disallowed reference licence")
        if not row["photoSourcePage"].startswith("https://"):
            errors.append(identity + ": missing photo source link")
        source = read("SourceArt/NationalTreasures_v1/" + identity + ".json")
        selected = source.get("selected", {})
        if selected.get("url") != row["imageUrl"] or selected.get("licenseCode") != row["licenseCode"]:
            errors.append(identity + ": manifest and chosen reference disagree")
        local = selected.get("localReference", "SourceArt/NationalTreasures_v1/" + identity + ".jpg")
        if not (ROOT / local).is_file():
            errors.append(identity + ": selected photo file is missing")
        if selected.get("sha256") and (ROOT / local).is_file():
            digest = hashlib.sha256((ROOT / local).read_bytes()).hexdigest()
            if digest != selected["sha256"]:
                errors.append(identity + ": reference fingerprint changed")
    asset = ROOT / ("Assets/_Project/Resources/" + row["resourcePath"] + ".png")
    version = row["resourcePath"].rsplit("_", 1)[-1]
    matching = [p for p in prompts["entries"] if p["id"] == identity and p["version"] == version and p["status"] == "reviewed"]
    if not matching:
        errors.append(identity + ": no reviewed prompt/version record")
    try:
        with Image.open(asset) as image:
            alpha = image.getchannel("A")
            extrema = alpha.getextrema()
            if extrema[0] != 0 or extrema[1] == 0:
                errors.append(identity + ": image needs actual transparency and visible content")
            assets.append({"id": identity, "resourcePath": row["resourcePath"], "size": list(image.size), "visibleBounds": alpha.getbbox(), "licenseCode": row["licenseCode"]})
    except (OSError, ValueError) as error:
        errors.append(identity + ": " + str(error))
approximate_count = sum(r["status"] == "reviewed" and r.get("artKind") == "feature-based-substitute" for r in manifest["entries"])
result = {"catalogCount": 353, "reviewedAndApplied": len(seen), "remaining": 353-len(seen), "allCollectiblesCompleted": len(seen)==353, "referenceBasedCount": len(seen)-approximate_count, "featureBasedSubstituteCount": approximate_count, "allImagesReferenceBased": len(seen)==353 and approximate_count==0, "errors": errors, "assets": assets}
(ROOT / "Reports/NationalTreasureArtSnapshotValidation_2026-10-08.json").write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding="utf-8")
print(json.dumps({key: value for key, value in result.items() if key != "assets"}, ensure_ascii=False))
raise SystemExit(1 if errors else 0)
