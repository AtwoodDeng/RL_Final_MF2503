"""Advance explicit host decisions, preserving all Core masks and terminal rewards."""
from .projection_minimal import OutOfScope

class DecisionRouter:
    def __init__(self, encoder):
        self.encoder=encoder
        self.records=[]

    def classify(self, data):
        """Pure classification shared by offline inspection and live routing."""
        try:
            return self.encoder.encode(data),[]
        except OutOfScope as exc:
            reasons=getattr(exc,'reasons',[exc.reason])
            schema=self.encoder.schema
            if schema.get('routingMode')!='mixed' or set(reasons)-set(schema['fallbackReasons']): raise
            if schema.get('fallbackPolicy')!='first_legal_v1': raise ValueError('Unknown host policy')
            return None,reasons

    def advance(self, message, bridge):
        schema=self.encoder.schema
        limit=schema.get('maxHostSteps',10000)
        for _ in range(limit+1):
            if message['type']=='terminal': return message,None
            if message['type']!='decision': raise ValueError('Unexpected router message')
            observation,reasons=self.classify(message['data'])
            if observation is not None:
                return message,observation
            else:
                if _ == limit: raise ValueError('Host progression limit exceeded')
                mask=message['data']['mask']
                action=next(i for i,m in enumerate(mask) if m)
                row=dict(decisionId=message.get('decisionId'),controller='host',action=action,reasons=reasons,
                         eventPhase=message['data']['semantic']['eventPhase'])
                self.records.append(row)
                if hasattr(bridge,'record_routing'): bridge.record_routing(row)
                message=bridge.step(action)
        raise AssertionError('Unreachable router exit')
