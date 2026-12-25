"""Release check for the bilingual ending. No networking in the game.

The denominator is the global population in places affected by conflict.
Do not substitute casualties, displacement, military expenditure, or add
country-week exposure data (the same person may appear more than once).
A release checks the UN's current wording and reminds the packager to
reconcile a changed estimate. The build remains usable offline.
"""
from pathlib import Path
import argparse,json,re
from datetime import date
from urllib.request import Request,urlopen
from html import unescape
MOD=Path(__file__).resolve().parents[5]
SRC=MOD/'src/Visuals/Finale/ConflictPopulation.cs'
SOURCES=[
 'https://feature.undp.org/detect-the-threat/',
 'https://peacekeeping.un.org/en/node/127396',
 'https://dppa.un.org/en/news/with-a-quarter-of-the-world-directly-affected-by-violent-conflict-a-surge-in-investment',
 'https://documents.un.org/api/symbol/access?l=zh&s=E%2FC.16%2F2025%2F8&t=pdf',
 'https://www.un.org/en/peaceandsecurity/choose-people-and-planet',
 'https://documents.un.org/api/symbol/access?l=en&s=S%2F2025%2F687&t=pdf']
def main():
    a=argparse.ArgumentParser(description=__doc__)
    a.add_argument('--review',action='store_true')
    a.add_argument('--confirm',nargs=2,metavar=('CHINESE','ENGLISH'),help='Confirm an independently checked estimate for this release.')
    arg=a.parse_args()
    version=json.loads((MOD/'lily.json').read_text('utf-8-sig'))['version']
    code=SRC.read_text('utf8')
    checked=re.search(r'CheckedFor = "([^"]+)"',code)[1]
    if arg.confirm:
        cn,en=arg.confirm
        assert re.fullmatch(r'[0-9]+(?:\.[0-9]+)?[亿万]',cn) and re.fullmatch(r'[0-9]+(?:\.[0-9]+)? (?:billion|million)',en)
        assert round(float(cn[:-1])*(1e8 if cn.endswith('亿') else 1e4))==round(float(en.split()[0])*(1e9 if en.endswith('billion') else 1e6))
        cn=en=format(round(float(cn[:-1])*(1e8 if cn.endswith('亿') else 1e4)),',d')
        for field,word in [('CheckedFor',version),('CheckedOn',date.today().isoformat()),('Chinese',cn),('English',en)]:
            code=re.sub(field+r' = "[^"]+"',field+' = "'+word+'"',code)
        SRC.write_text(code,'utf8')
        print('Confirmed conflict-affected population for '+version)
        return
    if checked==version and not arg.review:return
    print('[Lily] Recheck the conflict-affected population for '+version+'. Previously checked for '+checked+'.')
    found=0
    print('Current estimate:',re.search(r'English = "([^"]+)"',code)[1])
    for url in SOURCES:
        print(url)
        if url.endswith('pdf'):continue
        try:
            raw=urlopen(Request(url,headers={'User-Agent':'Mozilla/5.0 (compatible; Lily/1.0; UN publication review)'}), timeout=4).read(2_000_000)
            html=re.sub(r'(?is)<(script|style)\b.*?</\1>', ' ',raw.decode('utf8','ignore'))
            words=' '.join(unescape(re.sub(r'<[^>]+>',' ',html)).split())
            for sentence in re.findall(r'[^.!?]{0,105}\b(?:(?:[\d.]+|one|two|three|four|five) billion|(?:over )?one[- ]quarter)\b[^.!?]{0,155}',words,re.I):
                if 'conflict' in sentence.lower():
                    print(' ',sentence.strip())
                    found+=1
        except Exception as e:print('Offline or unavailable',str(e))
    if not found:print('[Lily] Check the primary reports manually. No matching passage was available.')
    print('[Lily] After checking sources use population.py --confirm with both rounded strings.')
if __name__=='__main__':main()
