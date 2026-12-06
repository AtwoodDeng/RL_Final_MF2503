import sys,shutil,subprocess,os
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from Calibration import tune_mixed30 as m
c=m.c
out=Path(sys.argv[1]).resolve()
src=out/'diagnostic/source';src.mkdir(parents=True,exist_ok=True)
origin=c.BASE/'results/_local/20261204_125932_661301_backloaded/config/harness_source'
for p in origin.glob('*'):
    if p.is_file():shutil.copy2(p,src/p.name)
lib=out/'diagnostic/lib';lib.mkdir(exist_ok=True)
for name in ['P10Framework.dll','P10Battle.Core.dll']:shutil.copy2(out/'harness'/name,lib/name)
p=src/'BattleRunner.cs';text=p.read_text(encoding='utf-8-sig')
marker='battle.Update(dt, cmd);'
assert text.count(marker)==1
text=text.replace(marker,marker+'''
                if (battle.FrameIndex > 3500 && battle.FrameIndex % 150 == 0) {
                    var diagnosticUnits = new List<FsUnitLogic>();
                    battle.EntityService.CollectEnemyUnits(diagnosticUnits);
                    foreach(var unit in diagnosticUnits) if(unit.IsLive())
                        Console.Error.WriteLine($"[HP] {battle.FrameIndex} {unit.DisplayName} hp={unit.HpCurrent}/{unit.HpMax} armor={unit.ArmorCurrent}");
                }
''')
p.write_text(text,encoding='utf-8')
text=text.replace('var value = SumDamage(info);', '''if (info.Target?.TeamID == BattleUnitTeam.Enermy && _battle.FrameIndex > 3500 && info.FinalDamageList != null && info.FinalDamageList.Any(v=>v<0)) Console.Error.WriteLine($"[NEG] frame={_battle.FrameIndex} source={info.Source?.DisplayName} target={info.Target.DisplayName} skill={info.Skill?.Key} damage={string.Join(",",info.FinalDamageList)} hp={info.Target.HpCurrent}");
                var value = SumDamage(info);''')
text=text.replace('private void OnHeal(GE_AnyUnitHealAfter evt)\n            {','''private void OnHeal(GE_AnyUnitHealAfter evt)
            {
                var healInfo=evt?.DamageInfo;
                if (healInfo?.Target?.TeamID == BattleUnitTeam.Enermy && _battle.FrameIndex > 3500) Console.Error.WriteLine($"[HEAL] frame={_battle.FrameIndex} source={healInfo.Source?.DisplayName} target={healInfo.Target.DisplayName} skill={healInfo.Skill?.Key} amount={string.Join(",",healInfo.FinalDamageList)} hp={healInfo.Target.HpCurrent}");''')
p.write_text(text,encoding='utf-8')
c.note(out,'诊断准备：不改Core/表/系数，冻结原Harness源码添加只读HP日志；复跑地区1原35轮完整20队×2种子，诊断异常不用于标定。')
env=dict(os.environ);env['APPDATA']=str(out/'diagnostic/appdata');env['DOTNET_CLI_HOME']=str(out/'diagnostic/dotnet_home')
localnuget=Path(env['APPDATA'])/'NuGet';localnuget.mkdir(parents=True,exist_ok=True)
shutil.copy2(c.ROOT/'Tools/BattleLab/NuGet.config',localnuget/'NuGet.Config')
subprocess.run(['dotnet','build',str(src/'Curve.csproj'),'-c','Release','-o',str(out/'diagnostic/harness'),'--configfile',str(c.ROOT/'Tools/BattleLab/NuGet.config'),'-p:NuGetAudit=false'],check=True,env=env)
coefs=c.read(out/'raw/667301/r035/parameters.json')['coefs']
r=m.batch(out,667301,coefs,[3510001,3510002],'diagnostic02',runtime=out/'diagnostic/harness/P10Battle.Harness.dll',allow_invalid=True)
old=c.read(out/'raw/667301/r035/result.json')
assert r['wins']==old['wins'] and [(w['attempted'],w['cleared']) for w in r['waves']]==[(w['attempted'],w['cleared']) for w in old['waves']]
c.note(out,'诊断40局完成，胜负/逐战计数与原异常批次相同；HP日志已保存。')
