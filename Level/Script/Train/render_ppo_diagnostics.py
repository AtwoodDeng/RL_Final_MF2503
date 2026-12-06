"""Six PPO diagnostic panels following Research/PVP, plus all 100-step values."""
import json,html,math
from pathlib import Path

def render(run):
    run=Path(run);out=run/'analysis';training=json.loads((out/'training_metrics_100.json').read_text(encoding='utf-8'));evaluation=json.loads((out/'curve.json').read_text(encoding='utf-8'))
    panels=[('Mean training episode reward',[(training,'meanTrainingNativeReward','native training reward')]),
            ('Policy loss',[(training,'policy_loss','policy loss')]),('Value loss',[(training,'value_loss','value loss')]),
            ('Entropy',[(training,'entropy','entropy = -entropy_loss')]),
            ('Approx KL',[(training,'approx_kl','approx KL')]),('Clip fraction',[(training,'clip_fraction','clip fraction')])]
    parts=['<svg xmlns="http://www.w3.org/2000/svg" width="1500" height="850" viewBox="0 0 1500 850"><rect width="1500" height="850" fill="white"/>']
    for index,(title,series) in enumerate(panels):
        left=(index%3)*500+65;top=(index//3)*420+55;w=405;h=290
        vals=[r.get(key) for rows,key,label in series for r in rows if r.get(key) is not None and math.isfinite(r[key])];lo=min(vals or [0]);hi=max(vals or [1]);span=hi-lo or 1;lo-=span*.08;hi+=span*.08
        parts.append(f'<text x="{left}" y="{top-25}" font-size="19">{html.escape(title)}</text>')
        for tick in range(5):
            y=top+h-tick*h/4;v=lo+(hi-lo)*tick/4
            parts.append(f'<path d="M {left} {y} h {w}" stroke="#ddd"/><text x="{left-5}" y="{y+4}" text-anchor="end" font-size="11">{v:.3g}</text>')
        for tick in (0,5000,10000,15000):
            x=left+w*tick/15000;parts.append(f'<text x="{x}" y="{top+h+20}" text-anchor="middle" font-size="12">{tick}</text>')
        for n,(rows,key,label) in enumerate(series):
            color=['#2166ac','#d95f02'][n];points=[(left+w*r['step']/15000,top+h-h*(r[key]-lo)/(hi-lo)) for r in rows if r.get(key) is not None and math.isfinite(r[key])]
            parts.append(f'<polyline fill="none" stroke="{color}" stroke-width="1.6" points="'+ ' '.join(f'{x:.2f},{y:.2f}' for x,y in points)+'"/>')
            for x,y in points:parts.append(f'<circle cx="{x:.2f}" cy="{y:.2f}" r="2" fill="{color}"/>')
            parts.append(f'<text x="{left}" y="{top+h+43+n*17}" fill="{color}" font-size="12">{html.escape(label)}</text>')
    parts.append('</svg>');(out/'ppo_six_panels.svg').write_text(''.join(parts),encoding='utf-8')
    keys=list(training[0]);table='<table><thead><tr>'+''.join('<th>'+html.escape(k)+'</th>' for k in keys)+'</tr></thead><tbody>'
    for row in training:table+='<tr>'+''.join('<td>'+('—' if row[k] is None else str(row[k]))+'</td>' for k in keys)+'</tr>'
    table+='</tbody></table>'
    (out/'ppo_diagnostics.html').write_text('<!doctype html><meta charset="utf-8"><title>PPO diagnostics</title><style>body{font:14px system-ui;margin:24px}img{width:100%}table{border-collapse:collapse}td,th{border:1px solid #ddd;padding:6px;text-align:right}thead{position:sticky;top:0;background:white}</style><h1>PPO: 15000 steps / 150 updates</h1><p>Six panels follow Research/PVP. Training statistics use episodes completed in each 100-step interval; empty intervals remain blank. No initial or intermediate evaluation. Final pass rate and normalized reward are evaluated separately using 500 cases after 15000 steps. Training native reward differs between A and B/C; use normalized validation reward for comparison.</p><img src="ppo_six_panels.svg">'+table,encoding='utf-8')
    return out/'ppo_diagnostics.html'
