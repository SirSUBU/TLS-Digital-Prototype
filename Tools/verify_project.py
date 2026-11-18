"""Check the portable, ready-to-play project using only Python's standard library."""
import hashlib
import json
import pathlib
import sys

root = pathlib.Path(__file__).resolve().parents[1]
errors = []
manifest = json.loads((root / 'Documentation/AssetSources/manifest.json').read_text())
for item in manifest:
    path = root / item['project_path']
    if not path.is_file():
        errors.append(f'Missing supplied asset: {item["project_path"]}')
    elif hashlib.sha256(path.read_bytes()).hexdigest() != item['sha256']:
        errors.append(f'Asset differs from supplied source: {item["project_path"]}')

for folder in ('Assets/Prototype', 'Assets/Enemies'):
    for path in (root / folder).rglob('*'):
        if path.suffix == '.meta':
            continue
        if not pathlib.Path(str(path) + '.meta').is_file():
            errors.append(f'Missing Unity metadata: {path.relative_to(root)}.meta')

for relative in (
    'Assets/Prototype/Scenes/Prototype.unity',
    'Assets/Prototype/Data/PrototypeConfig.asset',
    'Assets/Prototype/Data/ArenaGrid.asset',
    'Assets/Prototype/Prefabs/Player.prefab',
    'Assets/Enemies/Prefabs/MeleeEnemy.prefab',
    'Assets/Enemies/Prefabs/RangedEnemy.prefab',
    'Assets/Enemies/Prefabs/EnemyLaser.prefab',
    'Assets/Enemies/Animations/Melee/MeleeAnimator.controller',
    'Assets/Enemies/Animations/Ranged/RangedAnimator.controller',
):
    if not (root / relative).is_file():
        errors.append(f'Missing ready-to-play asset: {relative}')

for path in (root / 'Assets').rglob('*.png'):
    if path.read_bytes().startswith(b'version https://git-lfs.github.com/spec/'):
        errors.append(f'Unresolved LFS image: {path.relative_to(root)}')

if errors:
    print('\n'.join(errors))
    sys.exit(1)
print(f'PASS: {len(manifest)} supplied assets match their sources; prototype metadata and generated assets exist.')
