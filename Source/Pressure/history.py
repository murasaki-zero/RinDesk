import os,sqlite3,time,zlib,json,sys,ctypes,tkinter as tk
from tkinter import ttk
from pathlib import Path
from bisect import bisect_left
ctypes.windll.user32.SetProcessDPIAware()
db=Path(os.environ["LOCALAPPDATA"])/"RinDeskKit"/"Data"/"Pressure"/"pressure.db"
con=sqlite3.connect(db.as_uri()+'?mode=ro',uri=True)
con.row_factory=sqlite3.Row
def date(t,fmt='%m-%d %H:%M:%S'):return time.strftime(fmt,time.localtime(t))
def unpack(t):
    return json.loads(zlib.decompress(con.execute('select procs from samples where t=?',(t,)).fetchone()[0]))
def fmt(x,f=1):return '—' if x==None else f'{x:,.{f}f}'
def rate(x,d):return None if x is None else x/d
colors=['#14966c','#d28b0a','#d94548']
labels=['正常','较高','严重']
root=tk.Tk()
root.title('Muelle   ·   内存压力历史')
root.geometry('1050x720')
root.minsize(880,550)
bg='#f5f7fa'
ink='#19283b'
root.configure(bg=bg)
root.option_add('*Font',('Microsoft YaHei UI',10))
style=ttk.Style()
style.theme_use('clam')
style.configure('Treeview',rowheight=28,font=('Microsoft YaHei UI',10),background='white',fieldbackground='white',borderwidth=0)
style.configure('Treeview.Heading',background='#e3eaf2',foreground=ink,font=('Microsoft YaHei UI',10,'bold'),borderwidth=0)
style.map('Treeview',background=[('selected','#265f9e')])
def frame():
    f=tk.Frame(root,bg=bg);f.pack(fill='x',padx=20,pady=5);return f
def label(p,s,size=10,b=False):
    return tk.Label(p,text=s,font=('Microsoft YaHei UI',size,'bold' if b else 'normal'),bg=bg,fg=ink,anchor='w')
def button(f,s,fn):
    ttk.Button(f,text=s,command=fn,padding=(8,5),width=9).pack(side='left',padx=3)
top=frame()
label(top,'内存压力',16,True).pack(side='left',pady=6)
boot=ttk.Combobox(top,state='readonly',width=31)
boot.pack(side='left',padx=16)
button(top,'上次开机',lambda:load(1))
button(top,'最新记录',lambda:load(0))
button(top,'压力峰值',lambda:jump(max(range(len(rows)),key=lambda i:(rows[i]['level'],-rows[i]['avail']/rows[i]['total']))))
badge=label(top,'',12,True);badge.pack(side='right')
status=label(frame(),'',11,True);status.pack(fill='x')
stats=label(frame(),'');stats.pack(fill='x')
chart=tk.Canvas(root,height=100,bg='white',highlightthickness=0)
chart.pack(fill='x',padx=20)
axis=frame()
first=label(axis,'',9);first.pack(side='left')
last=label(axis,'',9);last.pack(side='right')
label(axis,'点击图表定位时间   ·   柱高为物理内存使用率，颜色为压力等级   ·   空白表示缺采',9).pack()
tools=frame()
button(tools,'上一条',lambda:jump(pos-1))
button(tools,'下一条',lambda:jump(pos+1))
group=tk.BooleanVar(value=True)
tk.Checkbutton(tools,text='合并同名进程',bg=bg,variable=group,command=lambda:jump(pos)).pack(side='left',padx=7)
query=tk.StringVar()
ttk.Entry(tools,textvariable=query,width=16).pack(side='right')
label(tools,'筛选进程或 PID  ',9).pack(side='right')
compare=label(tools,'',9);compare.pack(side='left')
foot=frame()
label(foot,'私有提交含已换出的内存，工作集含共享页。进程 I/O 包含文件和设备等读写。页面读入也可能来自映射文件。',9).pack(side='left')
box=frame();box.pack_configure(expand=True,fill='both')
cols=['进程','数量 / PID','私有提交 MB','工作集 MB','提交变化 MB','CPU %','I/O MB/s']
tree=ttk.Treeview(box,columns=cols,show='headings')
scroll=ttk.Scrollbar(box,command=tree.yview)
tree.configure(yscrollcommand=scroll.set)
scroll.pack(side='right',fill='y');tree.pack(expand=True,fill='both')
order,desc=2,True
def sort(i):
    global order,desc
    desc=not desc if order==i else i!=0
    order=i;show()
for i,(col,width) in enumerate(zip(cols,[245,105,128,116,131,80,92])):
    tree.column(col,width=width,minwidth=56,anchor='w' if not i else 'e')
    tree.heading(col,command=lambda i=i:sort(i))
tree.tag_configure('stripe',background='#f4f8fc')
def show(*args):
    tree.delete(*tree.get_children())
    for i,col in enumerate(cols):tree.heading(col,text=col+((' ↓' if desc else ' ↑') if order==i else ''))
    term=query.get().casefold()
    items=[v for v in values if term in v[0].casefold() or (not group.get() and term in str(v[1]))]
    items.sort(key=lambda v:v[order] if v[order]!=None else (-1e20 if desc else 1e20),reverse=desc)
    for i,v in enumerate(items):
        tree.insert('','end',values=[*v[:2],*[fmt(x,2 if j==4 else 1) for j,x in enumerate(v[2:])]],tags=('stripe' if i%2 else '',))
def draw(*args):
    if not rows:return
    chart.delete('all')
    width=max(1,chart.winfo_width()-1)
    scale=width/max(1,times[-1]-times[0])
    bars={}
    for r in rows:
        x=int((r['t']-times[0])*scale)
        bars[x]=max(bars.get(x,(-1,0)),(r['level'],1-r['avail']/r['total']))
    for x,(l,h) in bars.items():
        chart.create_rectangle(x,99-94*h,min(width+1,x+max(1,scale*(10 if l else 30))),100,fill=colors[l],outline='')
    x=int((times[pos]-times[0])*scale)
    chart.create_line(x,0,x,100,fill=ink,width=3)
def jump(i):
    global pos,values
    pos=max(0,min(i,len(rows)-1))
    r=rows[pos];t=r['t'];g=2**30
    badge.config(text='●  压力'+labels[r['level']],fg=colors[r['level']])
    status.config(text=f"{date(t)}     可用 {r['avail']/g:.1f} / {r['total']/g:.1f} GB      已提交 {r['committed']/g:.1f} / {r['lim']/g:.1f} GB      CPU {fmt(r['cpu'])}%")
    stats.config(text=f"页面读入 / 写出   {fmt(r['pagein'],0)} / {fmt(r['pageout'],0)} 页/秒         磁盘吞吐   {fmt(rate(r['disk'],2**20))} MB/s         平均磁盘延迟   {fmt(rate(r['latency'],.001),2)} ms")
    def aggregate(t):
        data={}
        for name,pid,created,ws,priv,cpu,io in unpack(t):
            if not pid:continue
            key=name if group.get() else (pid,created)
            a=data.setdefault(key,[name,0,0,0])
            a[1]=a[1]+1 if group.get() else pid
            a[2]+=priv/1024;a[3]+=ws/1024
        return data
    prior=times[bisect_left(times,t-600)]
    before=aggregate(prior)
    compare.config(text='提交变化对比 '+date(prior,'%H:%M:%S') if prior<t else '暂无连续对比')
    delta={}
    if pos and t-times[pos-1]<=95:
        dt=t-times[pos-1]
        prev={(x[1],x[2]):x for x in unpack(times[pos-1])}
        for x in unpack(t):
            key=x[1],x[2]
            if key in prev:
                d=delta.setdefault(x[0] if group.get() else key,[0,0])
                d[0]+=max(0,x[5]-prev[key][5])/(10*dt*r['cores'])
                d[1]+=max(0,x[6]-prev[key][6])/(1024*dt)
    values=[v+[v[2]-before.get(k,[0,0,0])[2] if t>prior else None]+delta.get(k,[None,None]) for k,v in aggregate(t).items()]
    show();draw()
def load(i):
    global rows,times,boots
    boots=[x[0] for x in con.execute('select distinct boot from samples order by boot desc')]
    if not boots: return
    boot['values']=[('最近开机  ' if j==0 else '历史开机  ')+date(x) for j,x in enumerate(boots)]
    if len(boots)<2:top.winfo_children()[2].state(['disabled'])
    else:top.winfo_children()[2].state(['!disabled'])
    i=min(i,len(boots)-1);boot.current(i)
    rows=con.execute('select t,level,total,avail,committed,lim,pagein,pageout,cpu,disk,latency,cores from samples where boot=? order by t',(boots[i],)).fetchall()
    times=[r['t'] for r in rows]
    first.config(text=date(times[0]));last.config(text=date(times[-1]))
    jump(len(rows)-1)
def seek(event):
    t=times[0]+event.x/max(1,chart.winfo_width()-1)*(times[-1]-times[0])
    i=bisect_left(times,t)
    jump(i-1 if i and (i==len(times) or t-times[i-1]<times[i]-t) else i)
chart.bind('<Button-1>',seek)
chart.bind('<Configure>',draw)
boot.bind('<<ComboboxSelected>>',lambda e:load(boot.current()))
query.trace_add('write',show)
rows=[]
if '--check' in sys.argv:
    root.withdraw()
load(0)
if '--check' in sys.argv:
    root.update();print(status['text'],len(rows),len(values),tree.item(tree.get_children()[0])['values'])
    group.set(False);jump(pos);print(len(values));jump(0);sort(4);root.destroy()
else:root.mainloop()
