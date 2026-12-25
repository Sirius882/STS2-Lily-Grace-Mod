"""Six replies to a bell, then an occasional bird and wind over the meadow.
These small, non-looped stems use the same D/A/E motif as the main cue.
"""
from music import Session,OUT,pi,math

def write():
    OUT.mkdir(parents=True,exist_ok=True)
    for i,midi in enumerate([45,62,50,64]):
        m=Session(2.98,1820+i)
        if i%2==0:
            m.clack(0,.087,.37)
            m.bell(.019,midi,.21,.37,2.36,.653)
            m.bow(.026,midi-12,.068,1.75,.26)
        else:
            m.paper(.002,.032)
            m.piano(.043,midi,.21,2.71,-.34)
            m.piano(.19,[57,57,50][i//2],.082,2.21,-.41)
        m.write('talk'+str(i),.26,.17,.655,.34)
    for i in range(3):
        m=Session(7.7,1945+i)
        m.air(0,7.47,153,763,.015,(-1)**i*.26,1.495,.259)
        m.air(.09,6.38,751,1653,.004,(-1)**(i+1)*.54,1.94,.49)
        # A dove's coo sits low in the middle register with rounded falling
        # pitch. Two skipped pulses and drifting pan keep it away from the bell.
        for k in range(3):
            t=.09+.49*k
            f=498-i*47+(-26 if k==0 else 0)
            pan=(-.5 if i==0 else .43)-.09*k
            m.tone(t,.39,f,.078,pan,1.43,.067,f-75,.013)
            m.tone(t,.33,f*2,.009,pan,2,.048,(f-86)*2,.013)
        for j in range(9):
            m.air(3.04+.154*j,.189,283,1595,.015*math.sin(pi*(j+1)/10),-.72+.157*j,.044,1.7)
        m.write('meadow'+str(i),.139,.19,.785,1.81)
if __name__=='__main__':write()

