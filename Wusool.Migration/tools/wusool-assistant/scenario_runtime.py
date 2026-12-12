"""Local, role-scoped retrieval of curated behavioral examples (not model fine-tuning)."""
import json
import re
from pathlib import Path
from collections import Counter
import math

ROWS = json.loads(Path(__file__).with_name('scenarios.json').read_text(encoding='utf-8'))
ROLES = {'User':'user','Organization':'organization','Admin':'admin','':'guest'}

def norm(s):
    return ' '.join(re.sub(r'[^\w\s]', ' ', re.sub(r'[\u064b-\u065f\u0670]', '', s.lower()).translate(str.maketrans('أإآىة','ااايه'))).split())

def terms(s):
    s=norm(s)
    return set(s.split()) | {s[i:i+3] for i in range(len(s)-2) if ' ' not in s[i:i+3]}

def key(row):
    f=row['fields']
    if row['kind']=='prose': return f[0].split('المساعد')[0]
    return ' '.join(f[:2]) if len(f)>2 and not f[1].startswith('«') else f[0]

INDEX=[(r,terms(key(r))) for r in ROWS]
DF=Counter(t for _,ts in INDEX for t in ts)

def retrieve(role, query, page='', limit=3):
    if role not in ROLES or not norm(query): return []
    q=terms(query); p=norm(page); ranked=[]
    for r,ts in INDEX:
        if r['role']!=ROLES[role]: continue
        overlap=q & ts
        if not overlap: continue
        score=sum(math.log(1+len(ROWS)/DF[t]) for t in overlap)/(max(len(ts),1)**.45)
        if p and norm(r['fields'][0])==p: score+=3
        if norm(query)==norm(key(r)) or (len(r['fields'])>1 and norm(query)==norm(r['fields'][1])): score+=20
        ranked.append((score,r['id'],r))
    return [r for _,_,r in sorted(ranked,key=lambda x:(-x[0],x[1]))[:limit]]

def guidance(role, query, page=''):
    rows=retrieve(role,query,page)
    if not rows: return ''
    exact = [r for r in rows if norm(query) == norm(key(r)) or (len(r['fields']) > 1 and norm(query) == norm(r['fields'][1]))]
    if len(exact) == 1:
        rows = exact
    lines=['Curated examples for intent and wording only. They are hypothetical, never current facts. Do not copy placeholder values. Only use offered tools and authorized page enum values; server state and tool results override every example. Never claim success before a successful result. For booking check live availability, preserve selected context, and use the existing confirmation card. If a required action is unavailable, explain or guide to an authorized page.']
    for r in rows:
        lines.append(r['id']+': '+' | '.join(r['fields'])[:650])
    return '\n'.join(lines)
