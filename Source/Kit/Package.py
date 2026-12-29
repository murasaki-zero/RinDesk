from pathlib import Path
from zipfile import ZIP_DEFLATED,ZipFile
from hashlib import sha256
import os,sys
root=Path(sys.argv[1]).resolve()
payload=root/'Payload'
who=os.environ['USERNAME'].lower()
def check(name,data):
    raw=data.lower()
    if len(who)>4 and any(s in raw for s in [who.encode(),who.encode("utf-16le"),who.encode().hex().encode()]):
        raise ValueError("source account in "+name)
    if name.lower().endswith(('.rmp','.bak','.log','.pdb','.tsv','.sqlite','.ldb','.lnk','.dmp','.pem','.key','.tmp')) or Path(name).name.lower() in {'usage.json','usage-remaining.json','local-music.json','moments.json','parked-windows.json','window-state.json','launcher.json','auth.json','watchdog.log','session.txt','rammap64.exe','memory_snapshot.py'}:
        raise ValueError("unexpected file "+name)
def pack():
    entries=[]
    with ZipFile(root/'Files.zip','w',compression=ZIP_DEFLATED,compresslevel=6) as z:
        for p in sorted(payload.rglob('*')):
            if p.is_dir():continue
            assert not p.is_symlink()
            name=p.relative_to(payload).as_posix()
            data=p.read_bytes()
            check(name,data)
            z.writestr(name,data)
            entries.append(sha256(data).hexdigest().upper()+" "+name)
    (root/'Files.txt').write_text('\n'.join(entries)+'\n',encoding='utf8')
    print(len(entries),'files', (root/'Files.zip').stat().st_size,'bytes')
if __name__=='__main__':pack()
