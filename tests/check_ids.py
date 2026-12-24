# every id the world can send or expect, checked against the mod's tables
import re, pathlib
r = pathlib.Path(__file__).resolve().parent.parent
cs = (r/'src'/'Archipelago'/'APItems.cs').read_text(encoding='utf-8-sig')
w = r/'APWorld'/'whiteknuckle'
def table(f):
    return {n:int(i,16) for n,i in re.findall(r'^\s*"([^"]+)":\s*(0[xX][0-9A-Fa-f]+)',(w/f).read_text(encoding='utf-8-sig'),re.M)}
items, locs = table('items.py'), table('locations.py')
def block(name):
    m = re.search(rf'\b{name}\b\s*=\s*new[^{{;]*\{{(.*?)\n\s*\}};', cs, re.S)
    return '\n'.join(l for l in m[1].splitlines() if not l.strip().startswith('//'))
def byid(name): return {int(i,16):v for i,v in re.findall(r'\[(0[xX][0-9A-Fa-f]+)\]\s*=\s*"([^"]+)"', block(name))}
def keys(name): return re.findall(r'\["([^"]+)"\]\s*=', block(name))
def vals(name): return {k:int(i,16) for k,i in re.findall(r'\["([^"]+)"\]\s*=\s*(0[xX][0-9A-Fa-f]+)', block(name))}
fac, trink, mode, prog, flags = (byid(n) for n in ('APtoFullFacilityUpgrade','APIDtoTrinketUnlock','APIDtoModeUnlock','APIDtoProgressionUnlock','APIDtoFlags'))
cases = {int(x,16) for x in re.findall(r'case (0xA9\w+):', cs)}
fd = block('FacilityDict') if 'FacilityDict' in cs else ''
groups = {}
for m in re.finditer(r'\["([^"]+)"\]\s*=\s*new\s*\(\)\s*\{(.*?)\}', fd, re.S):
    groups[m[1]] = set(re.findall(r'\["([^"]+)"\]', m[2]))
bad = []
for n,i in items.items():
    if 0xAA10000 <= i <= 0xAAFFFFF:
        if i not in fac: bad.append((n,hex(i),'no facility entry: CRASH'))
        else:
            a,b = fac[i].split(' ')
            if a not in groups: bad.append((n,hex(i),f'facility group {a} unknown: CRASH'))
            elif b not in groups[a]: bad.append((n,hex(i),f'{a}/{b} not in FacilityDict'))
    elif 0xAC00000 <= i <= 0xACFFFFF:
        if i not in prog and i not in flags: bad.append((n,hex(i),'does nothing'))
    elif 0xAD00000 <= i <= 0xADFFFFF:
        if i not in trink: bad.append((n,hex(i),'no trinket entry: CRASH'))
    elif 0xAE00000 <= i <= 0xAEFFFFF:
        if i not in mode: bad.append((n,hex(i),'no mode entry: CRASH'))
    elif i not in cases: bad.append((n,hex(i),'does nothing'))
sendable = set(vals('RoomNameToAP').values()) | set(vals('FullFacilityUpgradetoAP').values()) | set(vals('ChallengeMedaltoAPID').values())
extra = {int(x,16) for f in (r/'src').rglob('*.cs') for x in re.findall(r'TryQueueLocation\((0[xX][0-9A-Fa-f]+)', f.read_text(encoding='utf-8-sig'))}
dupn = [k for k in keys('RoomNameToAP') if keys('RoomNameToAP').count(k)>1]
print('items:', len(items), ' locations:', len(locs))
print('item problems:'); [print('  ',*b) for b in bad]
print('locations the mod can never send:', [f'{n}={hex(i)}' for n,i in locs.items() if i not in sendable|extra])
print('duplicate room keys (mod would crash on load):', sorted(set(dupn)))
