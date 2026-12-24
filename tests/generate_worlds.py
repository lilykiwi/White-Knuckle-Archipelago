# generates many white knuckle worlds and reports which fail
import subprocess, pathlib, itertools, concurrent.futures as cf, sys
root = pathlib.Path(__file__).parent.resolve()
GEN = r"C:\ProgramData\Archipelago\ArchipelagoGenerate.exe"
base = dict(Total_Buffs=20, Starting_Debuffs=10, Starting_Trinket_Slots=3, Total_Trinket_Slots=5)
goals = ['pipeworks','habitation','abyss','nest','core','final']
cases = {}
for g, c, t in itertools.product(goals, ['off','open','locked'], ['false','true']):
    cases[f'{g}-{c}-train_{t}'] = dict(base, Goal_Region=g, Include_Challenge_Modes=c, Include_Training_Sector=t)
# edge values: lowest allowed buffs, trinket extremes
mins = dict(pipeworks=5, habitation=5, abyss=6, nest=8, core=11, final=13)
for g in goals:
    cases[f'{g}-minbuffs'] = dict(base, Total_Buffs=mins[g], Goal_Region=g, Include_Challenge_Modes='off', Include_Training_Sector='false')
    cases[f'{g}-maxed'] = dict(base, Total_Buffs=40, Starting_Debuffs=12, Starting_Trinket_Slots=10, Total_Trinket_Slots=10, Goal_Region=g, Include_Challenge_Modes='locked', Include_Training_Sector='true')
    cases[f'{g}-zeroed'] = dict(base, Starting_Debuffs=0, Starting_Trinket_Slots=0, Total_Trinket_Slots=0, Goal_Region=g, Include_Challenge_Modes='open', Include_Training_Sector='false')
def run(item):
    name, opts = item
    p = root/'players'/name; o = root/'out'/name
    p.mkdir(parents=True, exist_ok=True); o.mkdir(parents=True, exist_ok=True)
    body = ''.join(f"  {k}: '{v}'\n" if isinstance(v,str) else f"  {k}: {v}\n" for k,v in opts.items())
    (p/'wk.yaml').write_text('name: Tester\ngame: White Knuckle\nWhite Knuckle:\n  accessibility: full\n'+body)
    r = subprocess.run([GEN,'--player_files_path',str(p),'--outputpath',str(o),'--seed','1234','--spoiler','1'],
                       input='\n\n', capture_output=True, text=True, errors='replace', timeout=300)
    ok = any(o.glob('*.zip'))
    lines = [l for l in (r.stdout+r.stderr).splitlines() if 'Error' in l or 'rror:' in l]
    return name, ok, lines[-1] if lines else ''
todo = list(cases.items())
if len(sys.argv) > 1: todo = todo[:int(sys.argv[1])]
with cf.ThreadPoolExecutor(4) as ex:
    res = list(ex.map(run, todo))
bad = [(n,e) for n,ok,e in res if not ok]
print(f'{len(res)-len(bad)}/{len(res)} generated')
for n,e in bad: print('FAIL', n, e[:220])
