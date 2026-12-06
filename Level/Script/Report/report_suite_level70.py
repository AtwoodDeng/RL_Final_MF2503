"""All-stage charts, coefficient tables and candidate byte snapshot."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import json,sys,shutil,csv
from pathlib import Path
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib import font_manager
from matplotlib.ticker import PercentFormatter
from matplotlib.backends.backend_pdf import PdfPages
sys.path.append(str(Path.home()/'.cache/codex-runtimes/codex-primary-runtime/dependencies/python/Lib/site-packages'))
import Calibration.tune_suite_level70 as s
c=s.c
out=Path(c.read(c.SUITE/'pending_suite_level70.json')['path'])
infos=c.read(out/'config/stages.json')
font_manager.fontManager.addfont('C:/Windows/Fonts/msyh.ttc')
plt.rcParams.update({'font.family':'Microsoft YaHei','axes.unicode_minus':False,'font.size':10,'axes.spines.top':False,'axes.spines.right':False})
rows=[];allcoefs=[]
with PdfPages(out/'analysis/all_curves.pdf') as pdf:
 for sid,info in infos.items():
    p=out/'analysis'/f'{sid}_final.json'
    if not p.exists():p=out/'analysis'/f'{sid}_retained.json'
    if not p.exists():continue
    f=c.read(p);assert f.get('retained') or (f['converged'] and f['checks']['passAll']);r=f['result'];coefs=f['coefs']
    folder=out/'analysis'/sid;folder.mkdir(exist_ok=True)
    xs=[w['wave'] for w in info['fights']];labels=[f'{w["wave"]}\nLv{w["level"]}' for w in info['fights']]
    fig,axes=plt.subplots(3,1,figsize=(13,12),layout='constrained');ax=axes[0]
    ax.plot([0]+xs,[1]+[w['target'] for w in r['waves']],'--',color='#9b75b2',label='目标曲线',lw=2)
    ax.plot([0]+xs,[1]+[w['cumulative'] for w in r['waves']],color='#277bc0',label='独立400局实测',lw=2.2)
    ax.axhspan(.1,.2,color='#e9f3ea');ax.set(ylim=(0,1.13),ylabel='累计通过率',title=f'终局 {r["wins"]}/{r["scheduled"]} = {r["rate"]:.2%}')
    ax.yaxis.set_major_formatter(PercentFormatter(1));ax.legend(loc='lower left',frameon=False)
    for a,field,title,color in [(axes[1],'attackCoef','攻击系数','#d67e28'),(axes[2],'lifeCoef','生命系数','#369a7c')]:
        vals=[coefs[str(w['eventId'])][field] for w in info['fights']]
        a.plot(xs,vals,color=color,lw=2);a.set(title=title,ylabel='系数（倍）',ylim=(0,max(vals)*1.23))
        for x,y in zip(xs,vals):a.annotate(f'{y:.3f}',(x,y),xytext=(0,10),textcoords='offset points',ha='center',fontsize=9)
    for i,w in enumerate(info['fights']):
        color={'normal':'#277bc0','elite':'#e29a26','boss':'#cf4663'}[w['kind']];marker={'normal':'o','elite':'D','boss':'*'}[w['kind']]
        vals=[r['waves'][i]['cumulative'],coefs[str(w['eventId'])]['attackCoef'],coefs[str(w['eventId'])]['lifeCoef']]
        for a,y in zip(axes,vals):a.scatter(w['wave'],y,color=color,marker=marker,s=70,zorder=3)
        ax.annotate(f'{vals[0]*100:.1f}%',(w['wave'],vals[0]),xytext=(0,10),textcoords='offset points',ha='center',fontsize=9)
        allcoefs.append(dict(stage=int(sid),wave=w['wave'],kind=w['kind'],monsterLevel=w['level'],eventId=w['eventId'],**coefs[str(w['eventId'])]))
    for a in axes:a.set_xticks(xs,labels);a.grid(axis='y',alpha=.2);a.set_xlabel('关卡波次 / 怪物等级')
    fig.suptitle(f'{sid} {info["name"]} · {xs[-1]}波 · 怪物70–80级\n普通● / 精英◆ / BOSS★ · 狂暴开启',fontsize=16,weight='bold')
    fig.savefig(folder/'curves.png',dpi=140);pdf.savefig(fig);plt.close(fig)
    lines=[f'# {sid} {info["name"]}','',f'独立复核{r["wins"]}/{r["scheduled"]}={r["rate"]:.2%}；超时{r["timeouts"]}、技术错误{len(r["technical"])}；非BOSS曲线最大偏差{r["maxError"]*100:.2f}个百分点。',f'BOSS平均{r["waves"][-1]["meanSeconds"]:.2f}秒。本轮通过率优先；时长25–45秒检查：{"通过" if r["durationOk"] else "未满足"}。',
    '','![三项曲线](curves.png)','','|波次|类型|等级|目标通过率|实测通过率|生命系数|攻击系数|','|---:|---|---:|---:|---:|---:|---:|']
    for w,v in zip(info['fights'],r['waves']):
        a=coefs[str(w['eventId'])];lines.append(f'|{w["wave"]}|{ {"normal":"普通","elite":"精英","boss":"BOSS"}[w["kind"]]}|{w["level"]}|{v["target"]:.2%}|{v["cumulative"]:.2%}|{a["lifeCoef"]:.6f}|{a["attackCoef"]:.6f}|')
    if f.get('reused'):lines+=['','661301沿用上一轮已验证的独立400局结果，未重复跑测。']
    if f.get('retained'):lines+=['','用户要求停止调参，保留此已复核候选；未通过全部原严格验收。'+f['limitation']]
    (folder/'report.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
    rows.append(dict(stage=int(sid),name=info['name'],waves=xs[-1],rate=r['rate'],wins=r['wins'],maxError=r['maxError'],timeouts=r['timeouts'],bossSeconds=r['waves'][-1]['meanSeconds'],retained=f.get('retained',False)))
lines=['# 66测试关：70–80级重新标定','',f'已验证{len(rows)}/11关。661301作为参考沿用已有验证，其余关卡单独校准和独立400局复核。最多4个战斗进程、2关调度。',
'所有固定战斗怪物等级在70–80。系数以661301为起点，按各关事件收益、怪物阵容及固定队伍实测校准。累计通过率按全部开局计；同等级攻击递增。10关通过全部严格检查，667601按用户要求停止，保留零超时、17%的候选；其第24波精英下降4.25pp，小于同小节第16波普通战的4.50pp，未满足局部精英下降要求。',
'候选配置尚未覆盖正式表。生命系数无需单调；不同等级系数不等于实际属性。','',
'|关卡|专场/地区|波数|独立通过率|最大曲线偏差|BOSS秒数|曲线与系数|','|---|---|---:|---:|---:|---:|---|']
for r in rows:lines.append(f'|{r["stage"]}|{r["name"]}|{r["waves"]}|{r["rate"]:.2%}|{r["maxError"]*100:.2f}pp|{r["bossSeconds"]:.2f}|[查看]({r["stage"]}/report.md)|')
lines+=['','[全部曲线PDF](all_curves.pdf) · [全部系数JSON](all_coefficients.json) · [实验记录](../../../../实验记录.md)']
(out/'analysis/report.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
c.dump(out/'analysis/summary.json',rows);c.dump(out/'analysis/all_coefficients.json',allcoefs)
with (out/'analysis/all_coefficients.csv').open('w',encoding='utf-8-sig',newline='') as stream:
    writer=csv.DictWriter(stream,fieldnames=list(allcoefs[0]));writer.writeheader();writer.writerows(allcoefs)
fig,axes=plt.subplots(4,3,figsize=(16,16),layout='constrained')
for ax,row in zip(axes.flat,rows):
    suffix='retained' if row['retained'] else 'final'
    f=c.read(out/'analysis'/f'{row["stage"]}_{suffix}.json');waves=f['result']['waves']
    xs=[0]+[w['wave'] for w in waves]
    ax.plot(xs,[1]+[w['target'] for w in waves],'--',color='#a180b4',label='目标')
    ax.plot(xs,[1]+[w['cumulative'] for w in waves],color='#277bc0',marker='.',label='实测')
    ax.axhspan(.1,.2,color='#e9f3ea');ax.set(ylim=(0,1.05),title=f'{row["stage"]} · {row["rate"]:.2%}',xlabel='波次')
    ax.yaxis.set_major_formatter(PercentFormatter(1));ax.grid(alpha=.15)
for ax in list(axes.flat)[len(rows):]:ax.set_visible(False)
axes.flat[0].legend(frameon=False);fig.suptitle('70–80级怪物 · 各关累计通过率（独立复核400局/关）',fontsize=18)
fig.savefig(out/'analysis/overview.png',dpi=130);plt.close(fig)
if len(rows)==11:
    dest=out/'candidate/snapshot'
    if not dest.exists():shutil.copytree(out/'snapshot',dest)
    records=c.migration.records((dest/'P10BattleEventFight.bytes').read_bytes());fields=c.migration.fields_for('P10BattleEventFight')
    for a in allcoefs:
        row=s.m.decode(records[a['eventId']],fields);row.update(MonsterLevel=a['monsterLevel'],LifeCoef=a['lifeCoef'],AttackCoef=a['attackCoef']);records[a['eventId']]=c.migration.encode(row,fields)
    (dest/'P10BattleEventFight.bytes').write_bytes(b''.join(records.values()))
    files=c.datatable._hash_dir(dest);manifest=c.read(dest/'manifest.json');manifest.update(version=out.name+'_candidate',files=files,sha256=c.datatable._aggregate(files),totalBytes=sum(v['size'] for v in files.values()))
    c.dump(dest/'manifest.json',manifest)
print(out/'analysis/report.md')

