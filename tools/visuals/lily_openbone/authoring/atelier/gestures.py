"""Individual beat and arc design for newly illustrated actions.

Rows describe the far hand's displacement and roll, the stem rotation, the
three upper-body pivots, then a second, independently phrased arm gesture.
The closing three values are a lateral/vertical flourish and a late turn.
"""
from rig import *
from costume import NW, FW

#                                      primary           spine      free hand         gesture       follow
PROFILES={
'MendAndCleanse':    (188, 61, 58, 18, 6.3, 16,14, -83, 35,  9,'pour','close',   -28, 69,-18),
'FirstMeet':         (132,-57, 29, 12, 4.7,  6,28, -51,-30, -9,'heart','smile',  56,-31,-16),
'RunLilyRun':        (303,-83, 63, 26, 8.7,  4,51,-191, 91, 27,'banner','focus', 46, 70, 31),
'CureFear':          (171,-58, 48,-27, 2.1, 11, 7, -37,-51,  4,'butterfly','soft',-54, 23,-23),
'TwinBlend':         (166,-87, 26, 16,-2.9,  8,-7,-109,-55,-13,'pour','soft',   -63, 38, 42),
'PhantasmsEnd':      (297,-186,77,-12, 4.8, -9,27,-148,101, 31,'wings','focus',  37,-37, 25),
'Intimidate':        ( 41, 67, 12, 25,-3.1,  4,18, -34,-136,-32,'trick','focus',-39,-45,-11),
'CreepCloser':       ( 73, 72, 21,-12, 7.7, 12,21, -95,-22, 21,'trick','soft',  46, 31,-16),
'QuickPerfume':      (130,-72, 33,-20, 1.8,  9,19, -47,-67,-15,'pour','smile',  35,-47, 37),
'Shoot':             (215,-157, -3,  4, 5.7,  1,18,  46,120,-22,'shot','focus',  25,-23,  9),
'RequiemInADream':   (270,-73, 63,-11,-1.4,  8,11,-131, 89, 33,'arc','close',   -48,-73, 25),
'MetasIntervention': (216,-105,41,-15,-6.5, -6,-18,-127,-81,-19,'split','focus', 39, 31,-27),
'TimeToWakeUp':      (137,-92, 31, -6,-3.5, -8, 6, -53, 33, 18,'heart','smile',  19, 38, 23),
'ThenCloseYourEyes': (171, 17, 47,-24, 3.4, 17, 6, -27,-71,-12,'lull','close',  -14, 33, 15),
'IntoTheDreamCradle':(  3,-43,-13,-19,-2.1, 14,-9, -11,  2, -5,'cradle','close', 22, 17,-16),
'YouStaySafeToo':    (245,-72, 59, 11, 6.7,  8,34, -47,  6, 18,'heart','smile',  34, 18, 15),
'HoldOnToThisLuck':  (191,-198,43,-16,-2.7,-13,-9, -52,-61,  3,'star','smile',   -46, 51, 26),
'Ready':             ( 48,-36,  2,-18,-1.7,  7,-9, -24, 21,  8,'memory','soft',   28,  7, 17),
'WovenPhantasm':     (213,-12, 49, 12,-8.4, -8,-39,-104,-56,-21,'surprise','startle',-76,37,-38),
'WovenFairytale':    (219,-124,52,-23,-3.8, -9,-5,-147, 31, 26,'arc','smile',    72,-36,  9),
'RestInEndlessLight':(321,-113,79,-13, 1.5,-12,15,-154,112, 35,'phoenix','close',24, 39,-22),
'FairytalesFinale':  (196,-175,51,-23,-3.2,-16,-9, -66, -7,  9,'tower','close', -48, 83, 22),
'HollowPoint':       ( 31,-19,  4, -8,-4.1,  1,-25, -5, 19, -6,'resolve','focus', -28, 31,-22),
'MassHeal':          (249,-177,56,-17,-4.4, -8,-13,-187,53, 34,'wings','smile',  49,-54, 23),
'ThroughTheirEyes':  (190,-126,41,-17,-1.2,-11,12, -67,-44,-16,'salute','soft', 38,-26,-14),
'ExplosiveRound':    (211,-47, 73, 16, 4.2, -1,27,-169, 77, 22,'parry','focus',   41, 57, 11),
'DreamlandOfFlowers':(294, -9, 69, 24, 6.4, 10,28,-112, 16, 13,'sweep','smile',  -58, 47,-37),
'EbonyGatekeeper':   (167, 24, 51, 22, 4.3, 14,19, -65, 26, 18,'split','smile', -49,-36, 13),
'IvoryGatekeeper':   (301,-103,74,  7, 6.2,  2,31,-103,-18,-11,'trick','smile', 32, 21,-14),
'DreambellChime':    (171,-113,37,-14,-1.2, -8,-7, -96,-14,  0,'star','close',   34,-46, 42),
'DreamBlend':        (266,-113,58,-17, 2.1, -6,18, -63, 17,-14,'butterfly','soft',-71,31,32),
'AThousandLights':   (238,-153,45,-15,-4.2,-11, -8,-119, 35, 21,'wings','smile',-48,-76,-11),
'NewEnderLilies':    (148,-157,26,-19,-2.5,-10, 4, -94, 58, 19,'phoenix','close',69,-31, 18),
'NightTrainToTheStars':(282,-204,64,-11,-4.4,-14,-6,-146,61,21,'arc','soft',    -61,-52, 31),
'HereAmongTheLiving':(123, 53, 43, 31, 4.9, 16,15, -78,-43,  4,'road','smile',    63, 15,-22),
'WhiteBloomInRuins': (207, 78, 62, 29, 9.1, 17,32, -59, 67, 21,'road','soft',    -41,-79,-17),
'DawnShedsItsBlue':  (135,-73, 29,-14,-1.1, -8,-8,-162,118, 31,'wings','smile',  38, 73, 24),
'MayMyReverieNeverEnd':(-13,-64,-15,-3,2.4, 18,-14,-15, 16,  6,'dream','close', 11, 17,  7),
'DontBeAfraidWereHere':(232,-101,49, 6,4.1,  2,17,-148,-42,-14,'banner','soft', 27, 58,-19),
'TheBlueNight':      (  2,-29,  5,-21, 2.1, 13, 6, -92, 27, 11,'memory','close',-34, 31, 17),
'StationPutsch':     (263,  7, 63, 15, 7.7,  6,31, -73,-66,-21,'verdict','focus',17,29, 19),
'ScienceInPeace':    (169,-25, 37,-16, 5.3, 13,21, -13,-56, -7,'pour','soft',   -12, 26,-14),
'LastCall':          ( 79, 71, 15, 21,-3.7, 11,-17,-132,-238,-58,'lull','startle',-23,38,9),
'MetaOwnerOfSomnoire':(117,-166,27,-20,-6.2,-17,-21,-131,98,34,'recall','focus', 26,-47, 27),
'Encirclement':      (264,-35, 74,  6, 5.9,  3,23, -73,-16,-27,'sweep','focus',   -85, 26, 18),
'NoReasonWeWar':     ( 98,113, 36, 33,-5.2,-11,-23,-123, 85, 23,'end','soft',    -24, 17, -9),
'CherishYourInstrument':(152,63,47,19,5.4,14,14, -61, 73,  8,'pour','close',     37, 23,-23),
'AllDelivered':      (177,-67, 49,-19,-2.7,  4,-12,-124,-21,-9,'salute','smile', -37, 49,-29),
'ExecuteTheWarCriminals':(259,-86,69,-6,4.5,-4,21,-115,41,19,'verdict','focus', -17, 56, 32),
}
def phrase(s,title,t,d,beat,profile):
    from motion import shade,bell,blink
    if profile is None:return
    a,b,c=profile[-3:]
    gather=bell(t,.03,beat*.48,beat*.98)
    sweep=bell(t,beat*.57,beat*.9,beat+(d-beat)*.31)
    release=bell(t,beat,beat+(d-beat)*.34,d-.119)
    half=bell(t,.37*beat,beat+.03,d*.87)
    s.chest_angle+=.027*c*(sweep-release)
    s.head_angle+=.051*b*(gather-.83*release)
    s.breath+=.39*half-.27*release
    if title=='Shoot':
        s.near=add(s.near,(18*sweep,-7*gather))
        s.gun_rot-=4*gather
        return
    if title=='FirstMeet':
        s.head_angle+=6.7*release;s.hip=add(s.hip,(11*half,6*gather))
    elif title=='RunLilyRun':
        s.near=add(s.near,(56*release,-48*sweep));s.chest_angle+=5.3*gather
        s.gust+=.68*half
    elif title=='CureFear':
        s.near=add(s.near,(21*release,-17*gather));s.gust*=.53
    elif title in ('IntoTheDreamCradle','MayMyReverieNeverEnd'):
        rock=sin(3*pi*t/d)*half
        s.hip=add(s.hip,(14*rock,0));s.chest_angle+=1.92*rock
        s.head_angle+=3.7*rock
        s.gust*=.37
    elif title=='TwinBlend':
        s.near=add(s.near,(-37*gather+45*release,44*sweep-28*release))
        s.near_a+=22*release-14*gather
    elif title in ('ScienceInPeace','CherishYourInstrument'):
        fingers=sin((t-beat)*22)*half
        s.near=add(s.near,(62*release,18*fingers))
        s.near_a+=7*fingers
        s.gust*=.49
    elif title=='LastCall':
        s.near=add(s.near,(-23*gather,13*release))
        s.near_a-=18*release;s.chest_angle-=3.5*release
    elif title=='TimeToWakeUp':
        s.head_angle+=14*gather-4.8*sweep
    elif title=='AllDelivered':
        s.near_a+=18*sin(17*t)*release
        s.near=add(s.near,(-17*release,-76*release))
    elif title=='DawnShedsItsBlue':
        s.near=add(s.near,(75*gather,43*release))
        s.chest_offset=add(s.chest_offset,(0,7*release-4*gather))
    elif title=='WovenPhantasm':
        s.near=add(s.near,(34*release,-30*sweep))
        s.head_angle+=5.3*bell(t,.77,.84,1.09)
    elif title=='MetaOwnerOfSomnoire':
        s.hip=add(s.hip,(-13*gather,-14*half))
        s.head_angle+=6.7*release
    else:
        s.near_a+=.28*c*(release-gather)
        s.near=add(s.near,(a*.28*release,-.3*b*gather))
    s.gust+=.003*abs(c)*half
    s.head_offset=add(s.head_offset,(.062*a*half,.054*b*release))

def features(s,title,t,d):
    from motion import shade,bell,blink
    if title=='AimedShot':s.eye=.086*bell(t,.21,.45,.67)+blink(t,.694,.159,.021)
    elif title=='PiercingRound':s.eye=.23*bell(t,.255,.533,.824)+blink(t,.894,.144,.009)
    elif title=='SurpriseStrike':s.eye=.28*bell(t,.136,.36,.481)+blink(t,.623,.152,.012)
    elif title=='Shoot':s.eye=.15*bell(t,.26,.49,.63)+blink(t,.821,.169,.019)
    elif title=='TimeToWakeUp':s.eye=shade(t,.029,.153,.344,.453)
    elif title=='MayMyReverieNeverEnd':s.eye=shade(t,.095,.397,1.27,1.59)
    elif title=='ThenCloseYourEyes':s.eye=shade(t,.1,.523,1.08,1.47)
    elif title=='Ready':s.eye=shade(t,.17,.39,.531,.738)
    elif title=='TheBlueNight':s.eye=shade(t,.199,.474,.996,1.32)
    elif title=='FirstMeet':s.eye=blink(t,.851,.21,.038)
    elif title=='LastCall':s.eye=.48*bell(t,.11,.46,.71)+blink(t,.83,.258,.059)
    elif title=='ExecuteTheWarCriminals':s.eye=blink(t,.17,.197,.055)
    elif title=='AllDelivered':s.eye=shade(t,.312,.613,.824,1.123)
    elif title=='NoReasonWeWar':s.eye=shade(t,.782,.993,1.14,1.415)
    elif title=='Intimidate':s.eye=.28*bell(t,.18,.416,1.034)

