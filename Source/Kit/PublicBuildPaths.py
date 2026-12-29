"""Remove the local build account from C compiler diagnostic file names."""
from pathlib import Path
import sys, os, struct, re
exe=Path(sys.argv[1])
data=bytearray(exe.read_bytes())
pe=struct.unpack_from('<I',data,60)[0]
assert data[pe:pe+4]==b'PE\0\0'
base=pe+24
assert struct.unpack_from('<H',data,base)[0]==523
assert struct.unpack_from('<Q',data,base+112+4*8)[0]==0, 'run before signing only'
sec=base+struct.unpack_from('<H',data,pe+20)[0]
ranges=[]
for n in range(struct.unpack_from('<H',data,pe+6)[0]):
 i=sec+40*n
 size,off=struct.unpack_from('<II',data,i+16)
 if data[i:i+6]==b'.rdata':ranges.append((off,off+size))
account=os.environ['USERPROFILE']
alias='C:\\Build\\'+('portable'+'_'*len(account))[:len(account)-9]
count=0
for enc in ('ascii','utf-16le'):
 src=account.encode(enc);dest=alias.encode(enc)
 assert len(src)==len(dest)
 for m in re.finditer(re.escape(src),data):
  i=m.start()
  value=bytes(data[i:i+960]).decode(enc,errors='replace').split('\0')[0]
  assert any(a<=i and i+len(src)<=b for a,b in ranges)
  assert value.endswith(('.c','.h')) and '\\vendor\\' in value.lower()
  data[i:i+len(src)]=dest
  count+=1
print('build references',count)
if count:exe.write_bytes(data)

