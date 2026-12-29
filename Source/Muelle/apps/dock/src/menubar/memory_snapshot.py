import sys, os, mmap, re, hashlib, subprocess, uuid, datetime, pathlib
import numpy as np
from pathlib import Path
root=Path.home()/'AppData'/'Local'/'RinDeskKit'/'Data'
tool=root/'RAMMap64.exe'
target=root/'memory.tsv'
def refresh():
    if hashlib.sha256(tool.read_bytes()).hexdigest()!='75cc24d4c0957995d56799e1a3118c3f074a5d920a1a796b0a81ce33dfd02b2f':
        raise ValueError('RAMMap signature changed')
    dest=root/(uuid.uuid4().hex+'.rmp')
    ps=Path(os.environ['SystemRoot'])/'System32/WindowsPowerShell/v1.0/powershell.exe'
    args=dict(os.environ,SM_RAM_EXE=str(tool),SM_RAM_DEST=str(dest))
    subprocess.run([str(ps),'-NoProfile','-NonInteractive','-Command',r"""$ErrorActionPreference='Stop';$p=Start-Process -FilePath $env:SM_RAM_EXE -ArgumentList ('"'+$env:SM_RAM_DEST+'"') -Verb RunAs -WindowStyle Hidden -Wait -PassThru;exit $p.ExitCode"""],check=True,env=args,creationflags=0x08000000)
    return dest
def parse(b,locked):
    def field(tag):
        a=b.find(b'<'+tag+b'>')+len(tag)+2
        e=b.find(b'</'+tag+b'>',a)
        return np.frombuffer(bytes.fromhex(b[a:e].decode()),'<u8')
    x=field(b'PageUseCounts').reshape(16,8)
    y=x[:,[3,4,6,7]].sum(1)
    start=b.find(b'<PfnDatabase>')+13
    end=b.find(b'</PfnDatabase>',start)
    if end-start != 384+int(x.sum())*48:raise ValueError('Unknown PFN layout')
    header=b[:start]
    system=set(b'dwm.exe fontdrvhost.exe winlogon.exe csrss.exe sihost.exe svchost.exe runtimebroker.exe taskhostw.exe ctfmon.exe shellexperiencehost.exe startmenuexperiencehost.exe searchhost.exe textinputhost.exe applicationframehost.exe explorer.exe'.split())
    guest=set()
    apps=set()
    for k,name,sid in re.findall(rb'<Process Key="(\d+)" Name="([^"]*)" ProcessId="\d+" SessionId="(\d+)">',header):
        name=name.lower()
        if name.startswith(b'vmware-vmx'):guest.add(int(k))
        elif sid not in (b'0',b'4294967295') and name not in system and not name.startswith(b'rammap'):apps.add(int(k))
    vmkeys=[int(k)%2**64 for k in re.findall(rb'<File Key="(-?\d+)" Path="[^"]*\.vmem"',header,re.I)]
    if not apps:raise ValueError("Missing process keys")
    vmmap=private=vmproc=0
    check=np.zeros((16,8))
    for a in range(start+384,end,48*180000):
        u=np.frombuffer(bytes.fromhex(b[a:min(end,a+48*180000)].decode()),'<u8').reshape(-1,3)
        use=u[:,0]&15
        state=(u[:,0]>>4)&7
        check+=np.bincount((use*8+state).astype(int),minlength=128).reshape(16,8)
        pids=(u[(use==0)&(state==6),0]>>9)&0x7fffffff
        private+=int(np.isin(pids,list(apps)).sum())
        if guest:vmproc+=int(np.isin(pids,list(guest)).sum())
        if vmkeys:
            keys=u[(use==1)&(state>=3)&(state!=5),2]&np.uint64(0xfffffffffffffff0)
            vmmap+=int(np.isin(keys,np.asarray(vmkeys,dtype=np.uint64)).sum())
    if not np.array_equal(check,x):raise ValueError("Inconsistent snapshot")
    vm_locked=min(int(y[10]),max(0,locked)//4096) if guest else 0
    virtual=vmmap+vmproc+vm_locked
    shared=int(y[1]+y[2])-vmmap
    kernel=int(y.sum())-private-virtual-shared
    if min(private,virtual,shared,kernel)<0:raise ValueError('Breakdown mismatch')
    return [n*4096 for n in [private,virtual,kernel,shared,vmmap,vm_locked,vmproc,int(y.sum())]]
initial=len(sys.argv)>2
path=Path(sys.argv[2]) if initial else refresh()
try:
    with path.open('rb') as f,mmap.mmap(f.fileno(),0,access=mmap.ACCESS_READ) as b:
        vals=parse(b,int(sys.argv[1]))
    date=datetime.datetime.fromtimestamp(path.stat().st_mtime).strftime('%m/%d %H:%M')
    tmp=root/(uuid.uuid4().hex+'.tmp')
    tmp.write_text('\t'.join([date]+list(map(str,vals))),encoding='utf8')
    os.replace(tmp,target)
    print(date,[round(v/2**30,3) for v in vals])
finally:
    if not initial and path.parent==root and path.suffix=='.rmp':
        path.unlink(missing_ok=True)

