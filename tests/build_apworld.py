# checks the world parses, packages it and puts it in archipelago
import ast, json, pathlib, zipfile, shutil, sys
root = pathlib.Path(__file__).resolve().parent.parent
src = root/'APWorld'
for p in (src/'whiteknuckle').glob('*.py'):
    try: ast.parse(p.read_text(encoding='utf-8-sig'))
    except SyntaxError as e: sys.exit(f'{p.name}:{e.lineno}: {e.msg}: {e.text}')
out = root/'tests'/'whiteknuckle.apworld'
with zipfile.ZipFile(out,'w',zipfile.ZIP_DEFLATED) as z:
    for p in (src/'whiteknuckle').rglob('*'):
        if not p.is_file() or {'__pycache__','Test'} & set(p.parts): continue
        name = p.relative_to(src).as_posix()
        if p.name == 'archipelago.json':
            # packaged worlds need these two from archipelago 0.7.0
            manifest = json.loads(p.read_text(encoding='utf-8-sig')) | {'version': 7, 'compatible_version': 7}
            z.writestr(name, json.dumps(manifest, indent=2))
        else:
            z.write(p, name)
shutil.copy(out, r'C:\ProgramData\Archipelago\custom_worlds')
print('built')
