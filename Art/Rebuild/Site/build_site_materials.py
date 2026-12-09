"""Write the URP surface assets for the Blender-authored site kit."""
import json
import re
import uuid
from pathlib import Path

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[2] / 'FeicuiCampus/Assets/FeicuiCampus'
OUT = PROJECT / 'Resources/Rebuild/Site/Materials'
TEMPLATE = PROJECT / 'Models/VELA_GT/Materials/Vela_Leather.mat'


def color(values):
    return '{{r: {:.6f}, g: {:.6f}, b: {:.6f}, a: 1}}'.format(*values)


def set_field(yaml, field, value):
    yaml, count = re.subn(rf'(?m)(    - _{field}: )[^\n]+', lambda row: row[1] + value, yaml)
    if count != 1:
        raise ValueError(f'Unexpected URP material template field {field}')
    return yaml


def main():
    palette = json.loads((HERE / 'landmark_palette.json').read_text(encoding='utf-8'))
    template = TEMPLATE.read_text(encoding='utf-8-sig')
    OUT.mkdir(exist_ok=True)
    for name, finish in palette.items():
        rgb = [int(finish['srgb'][i:i+2], 16) / 255 for i in (0, 2, 4)]
        yaml = template.replace('m_Name: Vela_Leather', f'm_Name: {name}')
        for field in ('Metallic', 'Smoothness'):
            yaml = set_field(yaml, field, str(round(finish[field.lower()], 4)))
        for field in ('BaseColor', 'Color'):
            yaml = set_field(yaml, field, color(rgb))
        if finish['emission']:
            yaml = yaml.replace('m_ValidKeywords: []', 'm_ValidKeywords:\n  - _EMISSION')
            yaml = yaml.replace('m_LightmapFlags: 4', 'm_LightmapFlags: 2')
            yaml = set_field(yaml, 'EmissionColor', color([c * finish['emission'] for c in rgb]))
        path = OUT / f'{name}.mat'
        path.write_text('\n'.join(line.rstrip() for line in yaml.splitlines()) + '\n', encoding='utf-8')
        meta = path.with_suffix('.mat.meta')
        if not meta.exists():
            guid = uuid.uuid5(uuid.NAMESPACE_URL, f'feicui-campus/rebuild/site/{name}').hex
            meta.write_text(f'fileFormatVersion: 2\nguid: {guid}\nNativeFormatImporter:\n  externalObjects: {{}}\n'
                            '  mainObjectFileID: 2100000\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n',
                            encoding='utf-8')
    print(f'{len(palette)} site materials')


if __name__ == '__main__':
    main()
