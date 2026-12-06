"""Offline paired report; never launches simulations."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import csv,json,random,sqlite3,statistics
from pathlib import Path
from level_challenge.config import OUT,read_json,write_json,REPO

def main():
 p=Path(read_json(OUT/'heldout_50x100_latest.json')['path']);result=read_json(p/'analysis/result.json')
 assert result['status'] in ('completed','completed_with_technical_missing') and result['counts']['total']==20000
 with sqlite3.connect(p/'config/budget.sqlite') as db:assert db.execute('select count(*) from starts').fetchone()[0]==20000
 target=REPO/'Research/Learn/Train'/f'{p.name[:15]}_新阵容50x100_最佳与最终'
 target.mkdir(exist_ok=False)
 rows=result['pairedTeams'];rng=random.Random(42817);stats=[]
 lines=['# 新阵容评测：最佳模型与最终模型','', '两个关卡各 50 个新阵容，每阵容 100 个新随机种子。两个模型在完全相同的案例上评测，共 20,000 局，无重试。', '',
 '沿用训练时冻结的战斗数据和引擎。6 人队按 ChaseType 分为 3 前排与 3 后排；阵营 11–14，随机 1–5 星，等级在战力基准等级 ±20% 内调整，战力偏差不超过 3%。星级抽样受最低等级战力可行性约束，因此最终分布不保证严格均匀。回血资源、帧率与战斗时限沿用旧评测；超时记为未通过。', '',
 '|关卡|模型|训练步数|通过/有效局数|有效通过率|超时未通过|技术缺失|','|---|---|---:|---:|---:|---:|---:|']
 for r in result['results']:lines.append(f'|{r["stage"]}|{r["model"]}|{r["step"]}|{r["wins"]}/{r.get("validEpisodes",5000)}|{r["winRate"]:.2%}|{r["timeouts"]}|{r.get("technicalMissing",0)}|')
 lines+=['','技术中断案例不计作战斗失败，报告有效案例通过率；配对比较仅纳入两个模型均有终局结果的案例。完整 5000 局通过率的上下界见 summary.json 的 plannedRateBounds。', '', '## 配对差异','', '差异为最佳模型减最终模型。区间以阵容为单位 bootstrap 重采样 10,000 次，保留同阵容内 100 局的相关性；用于描述本次样本不确定性，不包含重新训练的模型种子差异。','', '|关卡|通过率差异|95% 阵容重采样区间|最佳较好/相同/最终较好的阵容数|最佳独赢/最终独赢局数|','|---|---:|---|---|---|']
 for stage in (664111,664210):
  rs=[r for r in rows if r['stage']==stage];assert len(rs)==50
  diffs=[(r['bestWins']-r['finalWins'])/r.get('validPairs',100) for r in rs]
  samples=sorted(statistics.mean(rng.choices(diffs,k=50)) for _ in range(10000))
  stat=dict(stage=stage,difference=statistics.mean(diffs),bootstrap95=[samples[249],samples[9749]],bestBetter=sum(d>0 for d in diffs),equal=sum(d==0 for d in diffs),finalBetter=sum(d<0 for d in diffs),bestOnly=sum(r['bestOnly'] for r in rs),finalOnly=sum(r['finalOnly'] for r in rs));stats.append(stat)
  lines.append(f'|{stage}|{stat["difference"]*100:+.2f} pp|[{samples[249]*100:+.2f}, {samples[9749]*100:+.2f}] pp|{stat["bestBetter"]}/{stat["equal"]}/{stat["finalBetter"]}|{stat["bestOnly"]}/{stat["finalOnly"]}|')
 lines+=['','## 解释范围','', '最佳模型按旧 400 案例评测选定：664111 为 45,000 步，664210 为 85,000 步。本次未重新选择 checkpoint。最终模型均为 100,000 步，两个输入开关保持关闭。', '', '本次未在新案例上运行随机策略，因此不能把旧测试集的随机通过率作为本次严格配对基准。新旧测试的通过率变化也包含阵容与种子的变化。','',f'- [原始实验目录]({p.as_posix()})',f'- [实验总记录]({(OUT/"实验记录.md").as_posix()})','', '## 分阵容结果','', '|关卡|阵容|最佳通过/有效配对|最终通过/有效配对|差异|','|---|---|---:|---:|---:|']
 for r in rows:lines.append(f'|{r["stage"]}|{r["teamId"]}|{r["bestWins"]}/{r.get("validPairs",100)}|{r["finalWins"]}/{r.get("validPairs",100)}|{(r["bestWins"]-r["finalWins"])/r.get("validPairs",100)*100:+.2f} pp|')
 with (target/'分阵容结果.csv').open('w',encoding='utf-8-sig',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
 write_json(target/'summary.json',dict(**result,pairedStatistics=stats,source=str(p)))
 (target/'结果报告.md').write_text('\n'.join(lines),encoding='utf-8')
 with (OUT/'实验记录.md').open('a',encoding='utf-8') as f:f.write(f'\n- {p.name} 离线配对报告：[{target.name}]({target.as_posix()}/结果报告.md)，无新增战斗。\n')
 print(target);print(json.dumps(stats,ensure_ascii=False))
if __name__=='__main__':main()
