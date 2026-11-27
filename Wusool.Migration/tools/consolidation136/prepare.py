"""Generate reviewable SQL only. Never opens a connection or executes SQL."""
import json
from pathlib import Path
root=Path(__file__).resolve().parents[2]
a=root/'artifacts/database-architecture-audit/final-136'
out=root/'src/Wusool.Infrastructure/Persistence/Consolidation136'
base=json.loads((root/'artifacts/database-architecture-audit/minimum-practical/SOURCE_FEATURE_BASELINE.json').read_text())
target=json.loads((a/'SCHEMA_136.json').read_text())
merges=json.loads((a/'MERGES.json').read_text())
maps=json.loads((a/'COLUMN_MAP_136.json').read_text())
accepted=[m for m in merges if m['accepted']]
retired=[s for m in accepted for s in m['sources']]
new=['SavedItems','PersonalNotifications','CatalogTerms','LocalizedTexts','AccommodationNeeds']
q=lambda n:'['+n.replace(']',']]')+']'

def sqltype(c):
 t=c['type'];n=c.get('max_length',0)
 if t in ('nvarchar','nchar'):return f'{t}({"max" if n<0 else n//2})'
 if t in ('varchar','char','varbinary','binary'):return f'{t}({"max" if n<0 else n})'
 if t in ('decimal','numeric'):return f'{t}({c["precision"]},{c["scale"]})'
 if t in ('datetimeoffset','datetime2','time'):return f'{t}({c["scale"]})'
 return t

def guard(stage):
 return f"""-- Generated SQL; not automatically executed. Stage: {stage}.
IF DB_NAME()<>N'Wusool_Dev' OR CONVERT(nvarchar(128),SERVERPROPERTY('MachineName'))<>N'DESKTOP-D59CRII' OR SERVERPROPERTY('InstanceName') IS NOT NULL
 THROW 51136,N'Wrong target: original Wusool_Dev only',1;
IF @@TRANCOUNT=0 THROW 51136,N'Explicit deployment transaction required',1;
IF ISNULL(TRY_CONVERT(bit,SESSION_CONTEXT(N'Wusool136.BackupVerified')),0)<>1
 OR ISNULL(TRY_CONVERT(bit,SESSION_CONTEXT(N'Wusool136.MaintenanceActive')),0)<>1
 OR NULLIF(CONVERT(nvarchar(200),SESSION_CONTEXT(N'Wusool136.ApprovalReference')),N'') IS NULL
 THROW 51136,N'Backup/recovery, maintenance and approval gates required',1;
"""

def emit(name,body):
 (out/name).write_text(body+'\n',encoding='utf8')

def binding(src):
 rows=[r for r in maps if r['sourceTable']==src]
 if src.startswith('TicketService') and src in ['TicketServiceWeeklyHours','TicketServiceSpecialHours','TicketServiceClosedDates']:return None
 table=rows[0]['targets'][-1]['table'];mapping={r['sourceColumn']:r['targets'][-1]['column'] for r in rows}
 const={};where='1=1';present=None
 if table=='SavedItems':
  kind={'OrganizationFavorites':'organization','ServiceFavorites':'catalog-service','TicketServiceFavorites':'service','UserSavedPlaces':'branch'}[src];const={'Kind':f"'{kind}'",'MigratedFromLegacy':'CAST(1 AS bit)'};where=f"t.[Kind]='{kind}'"
 elif table=='PersonalNotifications':
  kind='user' if src=='UserNotifications' else 'admin';const={'SourceKind':f"'{kind}'"};where=f"t.[SourceKind]='{kind}'"
 elif table=='LocalizedTexts':
  kind={'OrganizationTranslations':'organization','BranchTranslations':'branch','ServiceTranslations':'catalog-service','TicketServiceTranslations':'ticket-service'}[src];const={'ResourceKind':f"'{kind}'"};where=f"t.[ResourceKind]='{kind}'"
 elif table=='CatalogTerms':
  ns='accessibility-feature' if src=='AccessibilityFeatures' else 'service-category';const={'Namespace':f"'{ns}'"};where=f"t.[Namespace]='{ns}'"
 elif table=='AccommodationNeeds':
  ns='booking' if src=='BookingSupportNeeds' else 'interview';const={'ScopeKind':f"'{ns}'"};where=f"t.[ScopeKind]='{ns}'"
 else:
  present={'UserCareerProfiles':'CareerPresent','BookingProposals':'ProposalPresent','SubscriptionEntitlements':'EntitlementPresent'}[src];where=f't.{q(present)}=1'
 key=next(i['columns'] for i in base[src]['indexes'] if i['name'].startswith('PK_'))
 return table,mapping,const,where,present,key

def readexpr(table,col,alias='t'):
 if table=='SavedItems' and col=='LegacyId':return f'COALESCE({alias}.[LegacyId],{alias}.[Id])'
 return f'{alias}.{q(col)}'

def paramtype(c):
 return c['type']+'(max)' if c['type'] in ('nvarchar','varchar') else sqltype(c)

def execddl(ddl):return "EXEC(N'"+ddl.replace("'","''")+"');"

# Additive expansion: no source table/column or old FK is dropped.
sql=guard('expand')+"""
IF (SELECT COUNT(*) FROM dbo.__EFMigrationsHistory)<>22 THROW 51136,N'Apply and verify the two approved pending migrations first',1;
IF (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0)<>151 THROW 51136,N'Expected unchanged 151-table source feature baseline',1;
"""
for n in new:
 t=target[n];parts=[]
 for c in t['columns']:
  if c.get('computed'):parts.append(f'{q(c["name"])} AS {c["computed"]}'+(' NOT NULL' if not c['is_nullable'] else ''))
  elif c.get('is_computed'):parts.append(f'{q(c["name"])} AS {c["computed_definition"]} PERSISTED')
  else:parts.append(f'{q(c["name"])} {sqltype(c)} '+('NULL' if c['is_nullable'] else 'NOT NULL'))
 pk=next(i for i in t['indexes'] if i['name'].startswith('PK_'))
 parts.append(f'CONSTRAINT {q(pk["name"])} PRIMARY KEY '+('CLUSTERED' if pk.get('clustered') else 'NONCLUSTERED')+' ('+','.join(map(q,pk['columns']))+')')
 for i,c in enumerate(t['checks']):parts.append(f'CONSTRAINT {q("CK_"+n+"_136_"+str(i+1))} CHECK ({c})')
 sql+=f'IF OBJECT_ID(N\'dbo.{n}\') IS NOT NULL THROW 51136,N\'Unexpected existing {n}\',1;\nCREATE TABLE dbo.{q(n)} (\n '+',\n '.join(parts)+'\n);\n'
for n in target:
 if n not in base:continue
 cols={c['name'] for c in base[n]['columns']}
 for c in target[n]['columns']:
  if c['name'] not in cols:
   sql+=f'ALTER TABLE dbo.{q(n)} ADD {q(c["name"])} {sqltype(c)} NULL; -- nullable-first; finalized after verified backfill\n'
# Scope keys required by typed new FKs; existing equivalent unique keys are retained.
for n in target:
 if n not in base:continue
 oldkeys=[i['columns'] for i in base[n]['indexes'] if i['is_unique'] and not i.get('filter')]
 for i in target[n]['indexes']:
  if i['is_unique'] and not i.get('filter') and i['columns'] not in oldkeys:
   sql+=f'ALTER TABLE dbo.{q(n)} ADD CONSTRAINT {q(i["name"])} UNIQUE ('+','.join(map(q,i['columns']))+');\n'
# New supporting indexes are deferred until nullable-first backfill is finalized.
deferredIndexes=[]
for n in target:
 if n not in base:continue
 oldnames={i['name'] for i in base[n]['indexes']}
 for i in target[n]['indexes']:
  if i['name'] in oldnames or (i['is_unique'] and not i.get('filter')):continue
  deferredIndexes.append(execddl('CREATE '+('UNIQUE ' if i['is_unique'] else '')+'NONCLUSTERED INDEX '+q(i['name'])+f' ON dbo.{q(n)} ('+','.join(map(q,i['columns']))+')'+(' WHERE '+i['filter'] if i.get('filter') else '')+';')+'\n')
# New-table indexes (FK target keys precede FK creation).
for n in new:
 for i in target[n]['indexes']:
  if i['name'].startswith('PK_'):continue
  sql+='CREATE '+('UNIQUE ' if i['is_unique'] else '')+'NONCLUSTERED INDEX '+q(i['name'])+f' ON dbo.{q(n)} ('+','.join(map(q,i['columns']))+')'+(' WHERE '+i['filter'] if i.get('filter') else '')+';\n'
 for f in target[n]['foreignKeys']:
  sql+=f'ALTER TABLE dbo.{q(n)} WITH CHECK ADD CONSTRAINT {q(f["name"])} FOREIGN KEY ('+','.join(map(q,f['columns']))+f') REFERENCES dbo.{q(f["parent"])} ('+','.join(map(q,f['parentColumns']))+') ON DELETE NO ACTION;\n'
emit('10-expand.sql',sql)

# Views and write adapters are created under separate names, allowing application
# cutover and verification BEFORE retirement of original source tables.
views=guard('compatibility views')
backfill=guard('backfill')
reconcile=guard('reconciliation')
for src in retired:
 info=binding(src);old=base[src]
 if info is None:
  projection=','.join(f'CAST(NULL AS {sqltype(c)}) AS {q(c["name"])}' for c in old['columns'])
  views+=execddl(f'CREATE VIEW dbo.{q("v136_"+src)} AS SELECT {projection} WHERE 1=0')+'\n'
  views+=execddl(f"CREATE TRIGGER dbo.{q('TR136_'+src+'_blocked')} ON dbo.{q('v136_'+src)} INSTEAD OF INSERT,UPDATE,DELETE AS BEGIN SET NOCOUNT ON; THROW 51136,N'Legacy hours authoring is retired; use canonical schedule workflow',1; END")+'\n'
  reconcile+=f"IF EXISTS(SELECT 1 FROM dbo.{q(src)}) THROW 51136,N'Nonempty legacy hours have no approved conversion: {src}',1;\n"
  continue
 table,mapping,const,where,present,key=info
 projection=','.join(f'CAST({readexpr(table,mapping[c["name"]])} AS {sqltype(c)}) AS {q(c["name"])}' for c in old['columns'])
 views+=execddl(f'CREATE VIEW dbo.{q("v136_"+src)} AS SELECT {projection} FROM dbo.{q(table)} t WHERE {where}')+'\n'
 join=lambda alias:' AND '.join(f'{readexpr(table,mapping[k])}={alias}.{q(k)}' for k in key)
 assignments={dest:f'i.{q(source)}' for source,dest in mapping.items()}
 if table=='SavedItems':
  assignments['Id']='NEWID()'
  if 'Version' in mapping:assignments['LegacyVersion']='i.[Version]'
  else:assignments['Version']='NEWID()'
 if table=='LocalizedTexts':
  assignments['Id']='NEWID()'
  if src=='BranchTranslations':assignments['OrganizationId']='(SELECT b.OrganizationId FROM dbo.Branches b WHERE b.Id=i.BranchId)'
  if src=='ServiceTranslations':assignments['OrganizationId']='(SELECT s.OrganizationId FROM dbo.CatalogServices s WHERE s.Id=i.ServiceId)'
  if src=='TicketServiceTranslations':
   assignments['OrganizationId']='(SELECT s.OrganizationId FROM dbo.TicketServices s WHERE s.Id=i.TicketServiceId)';assignments['BranchId']='(SELECT s.BranchId FROM dbo.TicketServices s WHERE s.Id=i.TicketServiceId)'
 assignments.update(const)
 pkdest={mapping[k] for k in key}
 if present:
  sets={k:v for k,v in assignments.items() if k not in pkdest};sets[present]='CAST(1 AS bit)'
  insert=f'UPDATE t SET '+','.join(f'{q(k)}={v}' for k,v in sets.items())+f' FROM dbo.{q(table)} t JOIN inserted i ON {join("i")} WHERE t.{q(present)}=0;'
  delete=f'UPDATE t SET '+','.join(f'{q(v)}=NULL' for k,v in mapping.items() if k not in key)+f', {q(present)}=0 FROM dbo.{q(table)} t JOIN deleted d ON {join("d")} WHERE {where};'
  backfill+=f'UPDATE t SET '+','.join(f'{q(k)}={v}' for k,v in sets.items())+f' FROM dbo.{q(table)} t JOIN dbo.{q(src)} i ON {join("i")} WHERE t.{q(present)}=0;\n'
 else:
  insert=f'INSERT dbo.{q(table)} ('+','.join(map(q,assignments))+') SELECT '+','.join(assignments.values())+' FROM inserted i;'
  delete=f'DELETE t FROM dbo.{q(table)} t JOIN deleted d ON {join("d")} WHERE {where};'
  backfill+=f'INSERT dbo.{q(table)} ('+','.join(map(q,assignments))+') SELECT '+','.join(assignments.values())+f' FROM dbo.{q(src)} i WHERE NOT EXISTS(SELECT 1 FROM dbo.{q(table)} t WHERE {where} AND {join("i")});\n'
 updates={mapping[c]:f'i.{q(c)}' for c in mapping if c not in key and c!='CreatedAt'}
 # Root ownership fields are snapshots; parent identity keys never change.
 update='UPDATE t SET '+','.join(f'{q(k)}={v}' for k,v in updates.items())+f' FROM dbo.{q(table)} t JOIN deleted d ON {join("d")} JOIN inserted i ON '+' AND '.join(f'i.{q(k)}=d.{q(k)}' for k in key)+f' WHERE {where}'
 if 'Version' in mapping:update+=f' AND t.{q(mapping["Version"])}=d.[Version]'
 update+=';'
 if not updates:update="THROW 51136,N'Relation contains no mutable fields',1;"
 for op,body in [('INSERT',insert),('UPDATE',update),('DELETE',delete)]:
  lock='';validation=''
  if op=='UPDATE':
   validation+='IF '+ ' OR '.join(f'UPDATE({q(k)})' for k in key)+" THROW 51136,N'Compatibility identity is immutable',1; "
   if 'CreatedAt' in mapping:validation+="IF EXISTS(SELECT 1 FROM inserted i JOIN deleted d ON "+' AND '.join(f'i.{q(k)}=d.{q(k)}' for k in key)+" WHERE i.CreatedAt<>d.CreatedAt) THROW 51136,N'Creation time is immutable',1; "
  count='inserted' if op in ('INSERT','UPDATE') else 'deleted'
  trigger=f'CREATE TRIGGER dbo.{q("TR136_"+src+"_"+op)} ON dbo.{q("v136_"+src)} INSTEAD OF {op} AS BEGIN SET NOCOUNT ON; {validation} {body} IF @@ROWCOUNT<>(SELECT COUNT_BIG(*) FROM {count}) THROW 51136,N\'Compatibility write count/concurrency mismatch\',1; END'
  views+=execddl(trigger)+'\n'
 # Per-source text bounds preserve old contracts and prevent a CAST from hiding loss.
 for c in old['columns']:
  dest=next(x for x in target[table]['columns'] if x['name']==mapping[c['name']])
  if c['type'] in ('nvarchar','varchar','char','nchar') and c['max_length']>0 and (dest['max_length']<0 or dest['max_length']>c['max_length']):
   condition=where.replace('t.','')
   views+=f'ALTER TABLE dbo.{q(table)} ADD CONSTRAINT {q("CK136_"+src+"_"+c["name"])} CHECK (NOT ({condition}) OR DATALENGTH({q(dest["name"])})<={c["max_length"]});\n'
 columns=','.join(q(c['name']) for c in old['columns'])
 reconcile+=f'IF (SELECT COUNT_BIG(*) FROM dbo.{q(src)})<>(SELECT COUNT_BIG(*) FROM dbo.{q("v136_"+src)}) OR EXISTS(SELECT {columns} FROM dbo.{q(src)} EXCEPT SELECT {columns} FROM dbo.{q("v136_"+src)}) OR EXISTS(SELECT {columns} FROM dbo.{q("v136_"+src)} EXCEPT SELECT {columns} FROM dbo.{q(src)}) THROW 51136,N\'Lossless reconciliation failed: {src}\',1;\n'
# Keep the old application authoritative and fully usable during expansion.
# Each source mutation is mirrored in the SAME SQL transaction; no browser/local dual store.
for src in retired:
 if binding(src) is None:continue
 old=base[src];pk=next(i['columns'] for i in old['indexes'] if i['name'].startswith('PK_'));cols=[c['name'] for c in old['columns']]
 join=' AND '.join(f'v.{q(k)}=d.{q(k)}' for k in pk)
 pair=' AND '.join(f'i.{q(k)}=d.{q(k)}' for k in pk)
 setters=','.join(f'{q(c)}=i.{q(c)}' for c in cols if c not in pk)
 version=' AND v.[Version]=d.[Version]' if 'Version' in cols else ''
 update=(f'UPDATE v SET {setters} FROM dbo.{q("v136_"+src)} v JOIN deleted d ON {join} JOIN inserted i ON {pair}{(" WHERE 1=1"+version) if version else ""};' if setters else "THROW 51136,N'Relation keys are immutable',1;")
 body=f"""CREATE TRIGGER dbo.{q("TR136_"+src+"_Mirror")} ON dbo.{q(src)} AFTER INSERT,UPDATE,DELETE AS BEGIN SET NOCOUNT ON; IF EXISTS(SELECT 1 FROM inserted) AND EXISTS(SELECT 1 FROM deleted) BEGIN {update} IF @@ROWCOUNT<>(SELECT COUNT_BIG(*) FROM inserted) THROW 51136,N'Mirrored update mismatch',1; END ELSE IF EXISTS(SELECT 1 FROM inserted) BEGIN INSERT dbo.{q("v136_"+src)} ({",".join(map(q,cols))}) SELECT {",".join(q(c) for c in cols)} FROM inserted; IF @@ROWCOUNT<>(SELECT COUNT_BIG(*) FROM inserted) THROW 51136,N'Mirrored insert mismatch',1; END ELSE BEGIN DELETE v FROM dbo.{q("v136_"+src)} v JOIN deleted d ON {join}{(" WHERE 1=1"+version) if version else ""}; IF @@ROWCOUNT<>(SELECT COUNT_BIG(*) FROM deleted) THROW 51136,N'Mirrored delete mismatch',1; END END"""
 views+=execddl(body)+'\n'

# EF stored-procedure mappings allow genuine view-only entity types (no fake table mappings).
for src in retired:
 old=base[src];pk=next(i['columns'] for i in old['indexes'] if i['name'].startswith('PK_'));columns=old['columns']
 version=next((c['name'] for c in columns if c['name']=='Version'),None)
 for op in ['insert','update','delete']:
  params=[]
  if op=='insert':params=[f'@{c["name"]} {paramtype(c)}'+(' OUTPUT' if c['name']=='Id' and c['name'] in pk and c['type']=='uniqueidentifier' else '') for c in columns]
  elif op=='update':
   for c in columns:
    if c['name'] in pk:params.append(f'@Original_{c["name"]} {paramtype(c)}')
    else:
     params.append(f'@{c["name"]} {paramtype(c)}')
     if c['name']==version:params.append(f'@Original_{c["name"]} {paramtype(c)}')
  else:params=[f'@Original_{c["name"]} {paramtype(c)}' for c in columns if c['name'] in pk or c['name']==version]
  if op!='insert':params.append('@RowsAffected int OUTPUT')
  where=' AND '.join(q(k)+'=@Original_'+k for k in pk)
  if version:where+=' AND '+q(version)+'=@Original_'+version
  if op=='insert':body=f'INSERT dbo.{q("v136_"+src)} ('+','.join(q(c['name']) for c in columns)+') VALUES ('+','.join('@'+c['name'] for c in columns)+');'
  elif op=='update':body=f'UPDATE dbo.{q("v136_"+src)} SET '+','.join(q(c['name'])+'=@'+c['name'] for c in columns if c['name'] not in pk)+' WHERE '+where+';'
  else:body=f'DELETE FROM dbo.{q("v136_"+src)} WHERE '+where+';'
  if op=='update' and all(c['name'] in pk for c in columns):body="THROW 51136,N'Relation contains no mutable fields',1;"
  if op=='insert' and any(c['name']=='Id' and c['name'] in pk and c['type']=='uniqueidentifier' for c in columns):body="IF @Id IS NULL OR @Id='00000000-0000-0000-0000-000000000000' SET @Id=NEWID(); "+body
  checks=''
  for c in columns:
   if c['type'] not in ('nvarchar','varchar') or c['max_length']<=0:continue
   parameters=([c['name']] if op=='insert' else (['Original_'+c['name']] if op=='delete' and (c['name'] in pk or c['name']==version) else ([] if op=='delete' else (['Original_'+c['name']] if c['name'] in pk else [c['name']]))))
   for name in parameters:checks+=f"IF DATALENGTH(@{name})>{c['max_length']} THROW 51136,N'Input exceeds original field length',1; "
  body=checks+body
  views+=execddl(f'CREATE PROCEDURE dbo.{q("usp136_"+src+"_"+op)} '+','.join(params)+' AS BEGIN SET NOCOUNT ON; '+body+(' SET @RowsAffected=@@ROWCOUNT;' if op!='insert' else '')+' END')+'\n'

# Initialize all root presence flags, and classify actual typed FK consumers.
for table,col,val in [('UserProfiles','CareerPresent','0'),('Bookings','ProposalPresent','0'),('Subscriptions','EntitlementPresent','0'),('BranchFacilities','FeatureNamespace',"'accessibility-feature'"),('CatalogServices','CategoryNamespace',"'service-category'"),('TicketServices','CategoryNamespace',"'service-category'")]:
 backfill+=f'UPDATE dbo.{q(table)} SET {q(col)}={val} WHERE {q(col)} IS NULL;\n'
 c=next(c for c in target[table]['columns'] if c['name']==col)
 backfill+=f'ALTER TABLE dbo.{q(table)} ALTER COLUMN {q(col)} {sqltype(c)} NOT NULL;\nALTER TABLE dbo.{q(table)} ADD CONSTRAINT {q("DF136_"+table+"_"+col)} DEFAULT ({val}) FOR {q(col)};\n'
# Inline backfills above need NULL presence treated as absent on first expansion.
backfill=backfill.replace('WHERE t.[CareerPresent]=0','WHERE ISNULL(t.[CareerPresent],0)=0').replace('WHERE t.[ProposalPresent]=0','WHERE ISNULL(t.[ProposalPresent],0)=0').replace('WHERE t.[EntitlementPresent]=0','WHERE ISNULL(t.[EntitlementPresent],0)=0')
for table in ['UserProfiles','Bookings','Subscriptions']:
 for idx,c in enumerate(target[table]['checks']):
  if 'Present]' in c:backfill+=f'ALTER TABLE dbo.{q(table)} WITH CHECK ADD CONSTRAINT {q("CK136_"+table+"_"+str(idx))} CHECK ({c});\n'
for table,present in [('UserProfiles','CareerPresent'),('Bookings','ProposalPresent'),('Subscriptions','EntitlementPresent')]:
 views+=execddl(f'CREATE TRIGGER dbo.{q("TR136_"+table+"_DeleteGuard")} ON dbo.{q(table)} AFTER DELETE AS BEGIN SET NOCOUNT ON; IF EXISTS(SELECT 1 FROM deleted WHERE {q(present)}=1) THROW 51136,N\'Clear the retained child component before deleting its parent\',1; END')+'\n'
backfill+=''.join(deferredIndexes)
# Add canonical scope constraints after exact namespace backfill; preserve old FKs until cutover.
for table in ['Bookings','BranchFacilities','CatalogServices','TicketServices']:
 for f in target[table]['foreignKeys']:
  if not any(c.startswith('Proposal') or c.endswith('Namespace') for c in f['columns']):continue
  backfill+=f'ALTER TABLE dbo.{q(table)} WITH CHECK ADD CONSTRAINT {q(f["name"])} FOREIGN KEY ('+','.join(map(q,f['columns']))+f') REFERENCES dbo.{q(f["parent"])} ('+','.join(map(q,f['parentColumns']))+');\n'
emit('20-backfill.sql',backfill);emit('30-compatibility.sql',views);emit('40-reconcile.sql',reconcile)

# Constraint cutover is separately gated; no source table is dropped here.
cutover=guard('constraint and application cutover')+"IF ISNULL(TRY_CONVERT(bit,SESSION_CONTEXT(N'Wusool136.ConstraintCutoverApproved')),0)<>1 THROW 51136,N'Explicit constraint cutover approval required',1;\n"
for table in ['BranchFacilities','CatalogServices','TicketServices']:
 for f in target[table]['foreignKeys']:
  if f['parent']!='CatalogTerms':continue
  cutover+=f"IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name=N'{f['name']}' AND is_disabled=0 AND is_not_trusted=0) THROW 51136,N'Validated canonical FK missing',1;\n"
 for f in base[table]['foreignKeys']:
  if f['parent'] in ['AccessibilityFeatures','ServiceCategories']:cutover+=f'ALTER TABLE dbo.{q(table)} DROP CONSTRAINT {q(f["name"])};\n'
cutover+=reconcile[len(guard('reconciliation')):]
# Freeze old source writes rather than silently splitting canonical and legacy stores.
for src in retired:
 cutover+=execddl(f'CREATE TRIGGER dbo.{q("TR136_"+src+"_Frozen")} ON dbo.{q(src)} INSTEAD OF INSERT,UPDATE,DELETE AS BEGIN THROW 51136,N\'Legacy storage is frozen after approved cutover\',1; END')+'\n'
cutover+="EXEC sys.sp_addextendedproperty @name=N'Wusool.Architecture136',@value=N'compatibility-ready';\n"
emit('50-cutover.REQUIRES-APPROVAL.sql',cutover)
retire=guard('source retirement')+"""IF ISNULL(TRY_CONVERT(bit,SESSION_CONTEXT(N'Wusool136.DestructiveApproved')),0)<>1
 OR ISNULL(TRY_CONVERT(bit,SESSION_CONTEXT(N'Wusool136.ApplicationVerified')),0)<>1
 THROW 51136,N'Separate destructive approval and verified application cutover required',1;
IF NOT EXISTS(SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'Wusool.Architecture136' AND CONVERT(nvarchar(100),value)=N'compatibility-ready') THROW 51136,N'Application schema cutover missing',1;
-- Reconciliation must be captured before enabling writers; later authorized deltas need their own reviewed ledger.
IF ISNULL(TRY_CONVERT(bit,SESSION_CONTEXT(N'Wusool136.ReconciliationVerified')),0)<>1 THROW 51136,N'Reconciliation evidence missing',1;
"""
# No candidate has inbound references beyond the four remapped FKs and category self-FK.
for table in target:
 if table not in base:continue
 names={i['name'] for i in target[table]['indexes']}
 for i in base[table]['indexes']:
  if i['name'] not in names and not i['name'].startswith('PK_'):retire+=f'DROP INDEX {q(i["name"])} ON dbo.{q(table)};\n'
for src in reversed(retired):retire+=f'DROP TABLE dbo.{q(src)};\n'
retire+="IF (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0)<>136 THROW 51136,N'Unexpected final physical table count',1;\n"
emit('90-retire.REQUIRES-DESTRUCTIVE-APPROVAL.sql',retire)
(out/'manifest.json').write_text(json.dumps({'newTables':new,'retired':retired,'compatibilityViews':['v136_'+s for s in retired],'schemaMode':'disabled until explicit cutover','sourceMigrationsPreserved':22},indent=2),encoding='utf8')
print('Generated staged SQL, 20 typed compatibility facades and separate approval-gated cutover/retirement. Executed nothing.')

