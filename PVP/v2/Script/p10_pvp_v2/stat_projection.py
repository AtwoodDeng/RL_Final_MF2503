"""Frozen, training-only standardization and eight-component PCA."""
import numpy as np
from .attributes import AttributeCalculator,ATTRIBUTES
from .cases import AccountCaseSampler

def fit_projection(cfg,catalog):
    calculator=AttributeCalculator(cfg.battle.snapshot)
    sampler=AccountCaseSampler(catalog,cfg.account,2026112901,'train')
    values=[]
    for _ in range(512):
        case=sampler.sample()
        for hero in case.candidates+case.opponent_slots:
            stats=calculator.calculate(hero)
            values.append(list(stats.values()))
    x=np.asarray(values,dtype=np.float64)
    # Signed log keeps physical magnitudes and fractional/negative modifiers stable.
    x=np.sign(x)*np.log1p(np.abs(x))
    mean=x.mean(0);scale=x.std(0);scale[scale<1e-10]=1
    z=(x-mean)/scale
    eig,vec=np.linalg.eigh(z.T@z/len(z));order=np.argsort(eig)[::-1]
    components=vec[:,order[:8]].T
    for row in components:
        if row[np.argmax(abs(row))]<0:row*=-1
    retained=float(eig[order[:8]].sum()/eig.sum())
    result=dict(version='harness_entry_stats_pca8_v2',attributes=list(ATTRIBUTES.values()),
        mean=mean.tolist(),scale=scale.tolist(),components=components.tolist(),
        explained_variance_ratio=retained,fit_seed=2026112901,fit_split='train',fit_cases=512,
        fit_heroes=len(x),source_hashes=calculator.sources,
        transform='signed_log1p_then_train_standardization_then_pca_no_whitening')
    return result

class StatProjection:
    def __init__(self,calculator,metadata):
        self.calculator=calculator;self.metadata=metadata
        self.mean=np.array(metadata['mean']);self.scale=np.array(metadata['scale'])
        self.components=np.array(metadata['components'])
    def encode(self,heroes):
        x=np.array([list(self.calculator.calculate(h).values()) for h in heroes],dtype=np.float64)
        z=(np.sign(x)*np.log1p(abs(x))-self.mean)/self.scale
        return (z@self.components.T).astype(np.float32)
