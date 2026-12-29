# envelhecer.py <pasta> <horas>: da a uma pasta ficticia horas anteriores de observacao, no estado e nos registros
import json,re,sys
p=sys.argv[1]+'/estabilidade-v1.json';h=float(sys.argv[2]);d=json.load(open(p));ms=lambda s:int(re.search(r'-?\d+',s)[0]);dt=lambda v:'/Date(%d)/'%v
r=d['Run'];s=ms(r['Start']);r['Start']=dt(int(s-h*3600e3));r['Totals']['UpSeconds']+=h*3600;r['Totals']['ValidSeconds']+=h*3600
if r.get('Counted') is not None:r['Counted']+=h*3600
for c in d.get('Cohorts') or []:c['UpSeconds']+=h*3600;c['ValidSeconds']+=h*3600
d['StreakStart']=d['BestStart']=r['Start']
import copy
first=copy.deepcopy(d['Hours'][0]);b=ms(first['Hour']);new=[]
for i in range(int(h),0,-1):
    x=copy.deepcopy(first);x['Hour']=dt(b-i*3600000);x['UpSeconds']=x['ValidSeconds']=3600;new.append(x)
d['Hours']=new+d['Hours'];open(p,'w').write(json.dumps(d).replace('/Date(','\\/Date(').replace(')/"',')\\/"'));import os
if os.path.exists(p+'.bak'):os.remove(p+'.bak')

# The logs of the session must be as old as the stretch: the candidate asks them if the parameters were the same since it began.
import glob
from datetime import datetime,timedelta
for dir in glob.glob(sys.argv[1]+'/diagnosticos-v57/2*'):
    old=os.path.basename(dir);new=(datetime.strptime(old[:15],'%Y%m%d-%H%M%S')-timedelta(hours=h)).strftime('%Y%m%d-%H%M%S')+old[15:]
    for f in glob.glob(dir+'/*.csv'):
        t=open(f,encoding='utf-8',newline='').read().replace(old,new)
        if os.path.basename(f).startswith('configuration_changes'):t=re.sub(r'(?m)^"(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d)',lambda m:'"'+(datetime.fromisoformat(m[1])-timedelta(hours=h)).strftime('%Y-%m-%dT%H:%M:%S'),t)
        open(f,'w',encoding='utf-8',newline='').write(t)
    os.rename(dir,os.path.join(os.path.dirname(dir),new))
