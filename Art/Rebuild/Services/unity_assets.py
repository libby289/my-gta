"""Write only the independent Services material assets and importer metadata."""
from pathlib import Path
from hashlib import sha256
import re

ART = Path(__file__).resolve().parent
ASSETS = ART.parents[2] / "FeicuiCampus/Assets/FeicuiCampus"
RES = ASSETS / "Resources"
MODELS = RES / "Rebuild"
SERVICES = MODELS / "Services"
ARCH = MODELS / "Architecture"
SCRIPT = ASSETS / "Scripts/World/CampusServices.cs"
SURFACES = ("ServiceJoinery", "ServiceCover")
NAMES = ("Clinic", "Market", "Post", "Books")


def guid(path):
    # A concurrent import may have assigned an ID before the artwork was finished.
    existing = path.with_name(path.name + ".meta")
    if existing.exists():
        match = re.search(r"(?m)^guid: ([0-9a-f]{32})$",existing.read_text(encoding="utf8"))
        if not match:
            raise ValueError(f"Invalid or incomplete metadata for {path}")
        return match[1]
    relative = path.relative_to(ASSETS).as_posix()
    return sha256(("FeicuiCampus/WindowDisplays/" + relative).encode()).hexdigest()[:32]


def save(path, text):
    path.write_text("\n".join(line.rstrip() for line in text.splitlines())+"\n", encoding="utf-8", newline="\n")


def meta(path, body):
    target = path.with_name(path.name + ".meta")
    if target.exists() and path in (SERVICES, SCRIPT):
        guid(path)
        return
    save(target, f"fileFormatVersion: 2\nguid: {guid(path)}\n"+body)


def material(name, src):
    path = SERVICES / (name+".mat")
    src = src.replace("  m_Name: FeicuiLitEmissive", "  m_Name: "+name)
    src = src.replace("  m_Name: FCX_Canopy", "  m_Name: "+name)
    save(path, src)
    meta(path, "NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n")


def main():
    meta(SERVICES, "folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n")
    meta(SCRIPT, "MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n")
    seed = (ARCH / "Textures/Window.png.meta").read_text(encoding="utf8").split("TextureImporter:",1)[1]
    seed = seed.replace("maxTextureSize: 1024","maxTextureSize: 2048").replace("compressionQuality: 50","compressionQuality: 85")
    seed = re.sub(r'wrap([UVW]): 0',r'wrap\1: 1',seed)
    for img in ("ServiceEnamel.png", "ServiceLight.png"):
        meta(SERVICES / img, "TextureImporter:"+seed)

    solid = (RES / "FeicuiLitEmissive.mat").read_text(encoding="utf8").split("--- !u!114")[0]
    solid = solid.replace("m_ValidKeywords: []","m_ValidKeywords:\n  - _EMISSION")
    solid = solid.replace("m_LightmapFlags: 0","m_LightmapFlags: 2")
    solid = re.sub(r"(?m)^    - _EmissionColor: .*", "    - _EmissionColor: {r: 1, g: 0.96, b: 0.9, a: 1}",solid)
    solid = solid.replace("- _Smoothness: 0.5","- _Smoothness: 0.31")
    for slot in ("_BaseMap","_MainTex","_EmissionMap"):
        img = "ServiceLight.png" if slot=="_EmissionMap" else "ServiceEnamel.png"
        key = f"- {slot}:\n        m_Texture: "
        assert key+"{fileID: 0}" in solid
        solid = solid.replace(key+"{fileID: 0}", key+"{fileID: 2800000, guid: "+guid(SERVICES/img)+", type: 3}")
    material("ServiceJoinery",solid)

    cover = (ARCH / "Materials/FCX_Canopy.mat").read_text(encoding="utf8").split("--- !u!114")[0]
    cover = re.sub(r"(?m)^    - (_BaseColor|_Color): .*$",r"    - \1: {r: 0.29, g: 0.48, b: 0.54, a: 0.075}",cover)
    if "  - _ALPHAPREMULTIPLY_ON" not in cover:
        cover = cover.replace("  - _SURFACE_TYPE_TRANSPARENT",
                              "  - _ALPHAPREMULTIPLY_ON\n  - _SCREENSPACEREFLECTIONSCONTRIBUTETRANSPARENT_OFF\n  - _SURFACE_TYPE_TRANSPARENT")
        cover = cover.replace("- _SrcBlend: 5","- _SrcBlend: 1")
    cover = cover.replace("m_LightmapFlags: 0","m_LightmapFlags: 4")
    material("ServiceCover",cover)

    # Match the host importer's axis conversion, file units and explicit material remap.
    seed = (ARCH/"FCX_north.fbx.meta").read_text(encoding="utf8")
    body = "  materials:\n"+seed.split("\n  materials:\n",1)[1]
    assert "addColliders: 0" in body and "bakeAxisConversion: 1" in body
    remap = "ModelImporter:\n  serializedVersion: 24600\n  internalIDToNameTable: []\n  externalObjects:\n"
    for name in SURFACES:
        remap += "  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n      name: "+name+"\n"
        remap += "    second: {fileID: 2100000, guid: "+guid(SERVICES/(name+".mat"))+", type: 2}\n"
    for name in NAMES:
        model = SERVICES/(name+".fbx")
        if model.is_file():
            meta(model,remap+body)


if __name__ == "__main__":
    main()
