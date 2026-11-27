"""Score new OBD readings and write alerts into fuel_alerts.
Usage:  python score.py --dsn "postgresql://user:pass@host/fleet" [--since 2026-01-01]
Reads obd_readings rows that have no alert/score yet (ts >= --since), flags anomalies with the saved model,
inserts rows into fuel_alerts (status='new'). An alert means "inspect", not "theft"."""
import argparse, joblib, pandas as pd, psycopg2
p=argparse.ArgumentParser(); p.add_argument('--dsn',required=True); p.add_argument('--since',default='1970-01-01')
p.add_argument('--model',default='fuel_anomaly_model.joblib'); a=p.parse_args()
M=joblib.load(a.model); gb,iso,feat=M['expected_model'],M['iforest'],M['features_expected']
con=psycopg2.connect(a.dsn)
df=pd.read_sql("""SELECT * FROM obd_readings r WHERE ts >= %s
  AND NOT EXISTS (SELECT 1 FROM fuel_alerts f WHERE f.reading_id=r.reading_id) ORDER BY ts""",con,params=[a.since])
for c in df.columns:
    if c not in ('ts',): df[c]=pd.to_numeric(df[c])
if df.empty: print('nothing to score'); raise SystemExit
df['expected_lp100']=gb.predict(df[feat])
F=pd.DataFrame({'resid':df.lp100-df.expected_lp100,'parked':df.parked_drop_l,'lp100':df.lp100,'harsh':df.harsh_events,'idle':df.idle_ratio,'speed':df.avg_speed})
df['score']=-iso.score_samples(F); al=df[iso.predict(F)==-1].copy()
def kind(r):
    if r.parked_drop_l>5: return 'possible_fuel_loss'
    if r.lp100<0.5*r.expected_lp100 or r.lp100>2*r.expected_lp100: return 'sensor_check'
    if r.harsh_events>=6: return 'driving_behavior'
    return 'high_consumption'
cur=con.cursor()
for r in al.itertuples():
    sev='low' if r.score<=.55 else 'medium' if r.score<=.65 else 'high'
    cur.execute("""INSERT INTO fuel_alerts(vehicle_id,reading_id,detected_at,alert_type,severity,anomaly_score,observed_lp100,expected_lp100,parked_drop_l,note,model_version)
      VALUES (%s,%s,%s,%s,%s,%s,%s,%s,%s,%s,%s)""",(int(r.vehicle_id),int(r.reading_id),r.ts,kind(r),sev,round(float(r.score),4),round(float(r.lp100),2),round(float(r.expected_lp100),2),round(float(r.parked_drop_l),2),'Flagged for inspection; not confirmed theft',M['version']))
con.commit(); print(f'scored {len(df)} readings, inserted {len(al)} alerts')
