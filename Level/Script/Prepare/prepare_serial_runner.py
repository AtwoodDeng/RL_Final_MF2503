"""Generate the stage-parameterized runner from the validated hero A runner."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

from pathlib import Path

root = Path(__file__).parents[1] / 'Train'
s = (root/'train_hero_upgrade_base.py').read_text(encoding='utf-8')
s = s.replace('parser.add_argument(\'--check-only\', action=\'store_true\')', "parser.add_argument('--check-only', action='store_true')\nparser.add_argument('--stage', type=int, required=True, choices=[662301,661301,664301,665301,667601,668601])")
s = s.replace('STAGE, STEPS, MODEL_SEED, ACTION_SEED = 662301, 5000, 20261204 + 662301, 2026120501', '''STAGE, STEPS, MODEL_SEED, ACTION_SEED = args.stage, 5000, 20261204 + args.stage, 2026120501
LONG = STAGE in (667601,668601)
EXPECTED = {'normal':10 if LONG else 6, 'elite':4 if LONG else 2, 'boss':1}
DENOMINATOR = 32 if LONG else 23
PLAN_NAMES = {662301:'英雄升级专场',661301:'Adventure专场',664301:'阵营升级专场',665301:'Combo专场',667601:'地区1地区2六十波',668601:'地区1地区2六十波'}
PENDING_REASON = ('Adventure/Combo dedicated value library and encoding not validated' if STAGE in (661301,665301)
                  else 'Latest skill value adoption standard explicitly marks reference library unpublished draft')''')
s = s.replace("assert counts == {'normal': 6, 'elite': 2, 'boss': 1}, counts", 'assert counts == EXPECTED, counts')
s = s.replace('assert abs(audit.progress - 22/23) < 1e-6', "assert abs(audit.progress - (1 if LONG else 22/23)) < 1e-6")
s = s.replace("audit = ComparisonReward(REWARDS['weighted']); audit.reset(msg)", "audit = ComparisonReward(REWARDS['weighted']); audit.reset(msg)")
s = s.replace("for arm,name in [('base','reward_original'),('weighted','reward_weighted_div23')]}", "for arm,name in [('base','reward_original'),('weighted','reward_weighted_div23')]}\nREWARDS['weighted']['weights'] = {k:v/DENOMINATOR for k,v in [('normal',1),('elite',3),('boss',10)]}")
s = s.replace("==9", "==sum(EXPECTED.values())")
s = s.replace("pendingArms=['B','C']", "pendingArms=['B']")
s = s.replace("pendingReason='Plan nine-metric masked input conflicts with current twelve-metric additive input'", 'pendingReason=PENDING_REASON')
s = s.replace("with Experiment('hero662301_baselines_A_5000', parameters)", "with Experiment(f'serial_{STAGE}_baselines_A_5000', parameters)")
s = s.replace("OUT/'hero_upgrade_A_latest.json'", "OUT/f'serial_{STAGE}_A_latest.json'")
s = s.replace("REPO/'Research/Level/Plan/2026-12-05_英雄升级专场基线与PPO5000步训练计划.md'", "REPO/f'Research/Level/Plan/2026-12-05_{PLAN_NAMES[STAGE]}基线与PPO5000步训练计划.md'")
s = s.replace("'662301.train'", "f'{STAGE}.train'")
s = s.replace("--package {package}'", "--package {package} --stage {STAGE}'")
s = s.replace("'# 英雄升级专场：四种基线与 A 版 PPO 5,000 步'", "f'# {STAGE}：四种基线与 A 版 PPO 5,000 步'")
s = s.replace('B/C 输入口径另行确定；测试阵容使用数为 0。', 'B 版价值输入依赖待准备，实际启动时必须使用归一化 Reward；测试阵容使用数为 0。')
s = s.replace('Execute frozen 662301 baselines and the unambiguous A arm; B/C run separately.', 'Execute one frozen stage: four baselines and A. Value+normalized-reward B remains pending.')
(root/'train_serial_stage_base.py').write_text(s,encoding='utf-8')
