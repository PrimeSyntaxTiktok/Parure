# -*- coding: utf-8 -*-
"""Assemble dist/Parure-Setup.exe : installateur (.NET Framework 4.8) + dist/Parure.exe compressé + tailles, empreinte et « PARUPAK1 ».
Usage : python scripts/setup.py   (après dotnet publish src -c Release -o dist)"""
import gzip, hashlib, os, re, struct, subprocess, sys

os.chdir(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
v = re.search(r'<Version>([^<]+)</Version>', open('src/Barre.csproj', encoding='utf-8').read()).group(1)
if subprocess.run(['dotnet', 'build', 'installateur', '-c', 'Release', '-nologo', '-v', 'q', f'-p:Version={v}']).returncode:
    sys.exit("L'installateur ne compile pas")
brut = open('dist/Parure.exe', 'rb').read()
gz = gzip.compress(brut, 9, mtime=0)
with open('dist/Parure-Setup.exe', 'wb') as f:
    f.write(open('installateur/bin/Release/net48/Parure-Installation.exe', 'rb').read())
    f.write(gz)
    f.write(struct.pack('<qq', len(brut), len(gz)) + hashlib.sha256(brut).digest() + b'PARUPAK1')
print(f'dist/Parure-Setup.exe {v} : {os.path.getsize("dist/Parure-Setup.exe") / 1e6:.1f} Mo')
