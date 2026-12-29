import ctypes as c, struct, time, sqlite3, zlib, json, traceback, os, logging
from logging.handlers import RotatingFileHandler
from pathlib import Path
import sys
root=Path(os.environ["LOCALAPPDATA"])/"RinDeskKit"/"Data"/"Pressure"
root.mkdir(parents=True,exist_ok=True)
db=root/'pressure.db'
k=c.WinDLL('kernel32',use_last_error=True)
nt=c.WinDLL('ntdll')
pdh=c.WinDLL('pdh')
ptr=c.c_void_p
k.GetTickCount64.restype=c.c_ulonglong
k.CreateMutexW.restype=ptr
def processes():
    # Windows x64 SYSTEM_PROCESS_INFORMATION, includes protected processes.
    size=4<<20
    while size<=128<<20:
        buf=c.create_string_buffer(size)
        used=c.c_ulong()
        rc=nt.NtQuerySystemInformation(5,buf,size,c.byref(used))
        if rc==0: break
        if rc!=-1073741820: raise RuntimeError(rc)
        size=max(size*2,used.value+65536)
    else: raise MemoryError()
    address=c.addressof(buf)
    off=0
    rows=[]
    while off+248<=used.value:
        def q(field): return struct.unpack_from('<Q',buf,off+field)[0]
        step=struct.unpack_from('<I',buf,off)[0]
        length=struct.unpack_from('<H',buf,off+56)[0]
        nameptr=q(64)
        if length and address<=nameptr<=address+used.value-length:
            name=c.wstring_at(nameptr,length//2)
        else: name='Idle' if q(80)==0 else 'System'
        rows.append([name,q(80),q(32),q(144)//1024,q(200)//1024,(q(40)+q(48))//10000,(q(232)+q(240))//1024])
        if not step: break
        off+=step
    return rows

class Rates:
    def __init__(self):
        self.query=ptr()
        self.counters=[]
        if pdh.PdhOpenQueryW(None,0,c.byref(self.query)): return
        for path in [r'\Memory\Pages Input/sec',r'\Memory\Pages Output/sec',r'\Processor(_Total)\% Processor Time',r'\PhysicalDisk(_Total)\Disk Bytes/sec',r'\PhysicalDisk(_Total)\Avg. Disk sec/Transfer']:
            h=ptr()
            self.counters.append(None if pdh.PdhAddEnglishCounterW(self.query,path,0,c.byref(h)) else h)
        pdh.PdhCollectQueryData(self.query)
    def read(self):
        result=[]
        if self.query: pdh.PdhCollectQueryData(self.query)
        for h in self.counters:
            v=c.create_string_buffer(16)
            if h and not pdh.PdhGetFormattedCounterValue(h,0x200,None,v) and struct.unpack_from('I',v)[0]<=1:
                result.append(round(struct.unpack_from('d',v,8)[0],6))
            else: result.append(None)
        return result+[None]*(5-len(result))

def classify(free,commit,pages):
    if free<4 or commit>=97 or (free<8 and pages>=1000): return 2
    if free<12 or commit>=88 or (free<20 and pages>=250): return 1
    return 0

def connect():
    con=sqlite3.connect(db,timeout=5)
    con.execute('pragma journal_mode=WAL')
    con.execute('pragma synchronous=FULL')
    con.execute('''create table if not exists samples(
      t integer primary key, boot integer, level integer, total integer, avail integer,
      committed integer, lim integer, pagein real, pageout real, cpu real, disk real,
      latency real, cores integer, procs blob)''')
    con.execute('create index if not exists byboot on samples(boot,t)')
    return con

def sample(con,rates,boot):
    now=int(time.time())
    mem=c.create_string_buffer(64)
    struct.pack_into('I',mem,0,64)
    if not k.GlobalMemoryStatusEx(mem): raise c.WinError()
    total,avail,limit,left=struct.unpack_from('4Q',mem,8)
    data=rates.read()
    level=classify(100*avail/total,100*(limit-left)/limit,sum(x or 0 for x in data[:2]))
    rows=processes()
    blob=zlib.compress(json.dumps(rows,ensure_ascii=False,separators=(',',':')).encode(),2)
    with con:
        con.execute('insert or replace into samples values (?,?,?,?,?,?,?,?,?,?,?,?,?,?)',
            (now,boot,level,total,avail,limit-left,limit,*data,os.cpu_count(),blob))
        con.execute('delete from samples where t<?',(now-14*86400,))
        if con.execute('pragma page_count').fetchone()[0]*con.execute('pragma page_size').fetchone()[0]>512*1024**2 and con.execute('pragma freelist_count').fetchone()[0]<128:
            con.execute('delete from samples where t in (select t from samples order by t limit 180)')
    (root/'level.tmp').write_text(str(level))
    os.replace(root/'level.tmp',root/'level')
    return len(rows),level,data,len(blob)

if __name__=='__main__':
    lock=k.CreateMutexW(None,False,'Local\\RinDeskPressureRecorder01')
    if not lock or c.get_last_error()==183: raise SystemExit
    logging.basicConfig(handlers=[RotatingFileHandler(root/'errors.log',maxBytes=131072,backupCount=1,encoding='utf8')],format='%(asctime)s %(message)s')
    k.OpenProcess.restype=ptr
    parent=ptr(k.OpenProcess(0x100000,False,int(sys.argv[1])))
    if not parent: raise SystemExit
    boot=int(time.time()-k.GetTickCount64()/1000)
    rates=Rates()
    time.sleep(1)
    con=None
    while k.WaitForSingleObject(parent,0)==258:
        try:
            if con is None:
                con=connect()
                prior=con.execute('select boot from samples order by t desc limit 1').fetchone()
                if prior and abs(prior[0]-boot)<10: boot=prior[0]
            _,level,_,_=sample(con,rates,boot)
            k.WaitForSingleObject(parent,10000 if level else 30000)
        except Exception:
            logging.exception('sample failed')
            if con: con.close()
            con=None
            time.sleep(10)

