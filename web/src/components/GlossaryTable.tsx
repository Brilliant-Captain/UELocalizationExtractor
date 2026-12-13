import {useEffect,useMemo,useState} from 'react';
import {Button} from './ui/button';
import {Dialog,DialogContent,DialogDescription,DialogFooter,DialogHeader,DialogTitle} from './ui/dialog';
import {useI18n} from '../i18n';
import {aiMessage} from '../lib/ai-messages';

type Term={id:string;source:string;target:string;status:string;context:string;definition:string;category:string;global:boolean;origin?:string;note:string};
type Props={canResume?:boolean;remaining?:number;report?:{status:string;processed:number;added:number;duplicates:number;conflicts?:number;empty:number;excluded:number;remaining:number;pendingReview?:number;detail:string;batchItems?:number;batchLimit?:string};active?:boolean;pending?:{action:string;time:string;items:number};now?:number;onPause?:()=>void;terms:Term[];project:string;revision:number;ready:boolean;onEdit:(term:Term)=>void;onNew:()=>void;onImport:()=>void;onAction:(op:string,data?:object)=>void};
const aiCandidate=(term:Term)=>term.status==='draft'&&(term.origin==='ai'||!term.origin&&term.note==='AI suggestion');
const labels:Record<string,[string,string]>={preferred:['首选','Preferred'],admitted:['允许','Admitted'],not_recommended:['不推荐','Not recommended'],deprecated:['过时','Deprecated'],draft:['草稿','Draft']};
export function GlossaryTable({canResume=false,remaining=0,report,active=false,pending,now=Date.now(),onPause,terms,project,revision,ready,onEdit,onNew,onImport,onAction}:Props){
 const {language}=useI18n();const tx=(zh:string,en:string)=>language==='en'?en:zh;
 const [search,setSearch]=useState(''),[page,setPage]=useState(0),[selected,setSelected]=useState<Set<string>>(new Set()),[deleting,setDeleting]=useState(false),[bulkStatus,setBulkStatus]=useState('preferred');
 useEffect(()=>{setSelected(new Set());setDeleting(false)},[project,revision,search]);
 useEffect(()=>setPage(0),[project,search]);
 useEffect(()=>setBulkStatus('preferred'),[project]);
 const matching=useMemo(()=>terms.filter(t=>[t.source,t.target,t.context,t.definition].join(' ').toLowerCase().includes(search.toLowerCase())),[terms,search]);
 const pages=Math.max(1,Math.ceil(matching.length/100)),current=Math.min(page,pages-1),visible=matching.slice(current*100,current*100+100);
 const candidates=matching.filter(aiCandidate);
 const toggle=(id:string)=>setSelected(old=>{const next=new Set(old);next.has(id)?next.delete(id):next.add(id);return next});
 const togglePage=(checked:boolean)=>setSelected(old=>{const next=new Set(old);for(const term of visible)checked?next.add(term.id):next.delete(term.id);return next});
 const selection={project,revision,ids:[...selected]};
 return <div className="ai-glossary-layout" id="ai-glossary">
  <section className="ai-card ai-glossary-tools"><header className="ai-section-heading"><div><span className="ai-kicker">01</span><h3>{tx('管理术语','Manage glossary')}</h3></div><span className="ai-section-caption">{terms.length} {tx('个词条','terms')}</span></header>
  <div className="ai-glossary-tool-grid"><div><h4>{tx('词条与文件','Terms & files')}</h4><div className="ai-actions"><Button disabled={!ready} onClick={onNew}>{tx('添加术语','Add term')}</Button><Button id="ai-import-terms" data-path-drop="ai.terms" variant="outline" disabled={!ready} onClick={onImport}>{tx('导入术语','Import')}</Button><Button id="ai-save-terms-as" variant="outline" disabled={!ready||terms.length===0} onClick={()=>onAction('exportTerms',selected.size?selection:{project,revision})}>{tx('另存术语','Save glossary as')}</Button></div></div><div><h4>{tx('AI 候选','AI candidates')}</h4><div className="ai-actions"><Button id="ai-extract-terms" variant="outline" disabled={!ready} onClick={()=>onAction('extractTerms',{resume:canResume})}>{active?tx('正在提取…','Extracting…'):canResume?tx('继续提取','Continue extraction'):tx('AI 提取候选','Extract candidates')}</Button><Button id="ai-reextract-terms" variant="outline" disabled={!ready} onClick={()=>onAction('extractTerms',{restart:true})}>{tx('重新提取','Re-extract')}</Button></div><p className="ai-inline-note" id="ai-terms-resume-hint">{canResume?tx(`从已保存进度继续，剩余 ${remaining} 条。`,`Continue from saved progress; ${remaining} entries remain.`):tx('提取候选后检查并设置术语状态。','Review extracted candidates and set their status.')}</p><p className="ai-inline-note">{tx('重新提取会从头处理原文，保留导入和人工词条。','Re-extract processes the source again and preserves imported and manual terms.')}</p></div><div><h4>{tx('跨项目词库','Shared glossary')}</h4><div className="ai-actions"><Button variant="outline" disabled={!ready} onClick={()=>onAction('loadGlobal')}>{tx('载入全局库','Load global')}</Button><Button variant="outline" disabled={!ready} onClick={()=>onAction('saveGlobal')}>{tx('保存全局词条','Save global terms')}</Button></div></div></div><details className="ai-help-details"><summary>{tx('提取规则与批次说明','Extraction rules & batching')}</summary>
  <p>{tx('提取使用已保存的翻译规则、提示词和目标语言；规则变化后重新生成 AI 草稿，导入和人工词条保留；已有译名优先，新候选只补充缺项。','Extraction uses saved rules, prompts and target language. Changed rules regenerate AI drafts while preserving imported and manual terms. Existing wording takes priority; AI candidates fill gaps.')}</p>
  <p>{tx('术语按上下文与输出容量自动组批；遇到截断或格式错误时自动缩批，稳定后逐步扩大。翻译任务的每批条数设置仅用于翻译。','Term batches adapt to context and output capacity, shrink after truncated or invalid replies, and grow after stable responses. The translation batch setting applies to translation only.')}</p>
  </details>
  {!!report?.batchItems&&<p id="ai-terms-batch" role="status">{tx('最近批次：','Last batch: ')}{report.batchItems}{tx(' 条',' entries')} · {aiMessage('batch.'+(report.batchLimit||'automatic'),language)}</p>}
  {report&&<p id="ai-terms-result" role="status">{tx('术语提取','Term extraction')} · {report.status==='complete'?tx('已完成','Complete'):report.status==='partial'?tx('部分完成，仍有条目待复核','Partially complete; some entries need review'):report.status==='error'?tx('未完成，请重试','Incomplete; retry'):report.status==='paused'?tx('已暂停','Paused'):tx('进行中','Running')} · {tx('已处理','Processed')} {report.processed} · {tx('新增','Added')} {report.added} · {tx('重复','Duplicates')} {report.duplicates} · {tx('保留已有译名','Kept existing terms')} {report.conflicts??0} · {tx('无候选','No candidate')} {report.empty} · {tx('规则排除','Excluded')} {report.excluded} · {tx('剩余','Remaining')} {report.remaining}{!!report.pendingReview&&<> · {tx('待重试／复核','Retry / review')} {report.pendingReview}</>}{report.status==='complete'&&report.added===0&&<><br/>{tx('没有新增术语：可能已处理、全部重复或模型返回空候选。可使用“重新提取 AI 候选”。','No new terms: entries may already be processed, duplicated or returned empty. Use Re-extract AI candidates to start again.')}</>}</p>}
  {active&&<div id="ai-terms-request" role="status" aria-live="polite"><p>{pending?.action==='terms'?<>{tx('正在等待模型返回本批','Waiting for the model to return this batch')} {pending.items}{tx(' 条',' entries')} · {tx('已等待 ','Elapsed ')}{Math.max(0,Math.floor((now-Date.parse(pending.time))/1000))}{tx(' 秒。合格条目会先保存并显示。',' s. Valid entries are saved and displayed first.')}</>:tx('正在准备术语请求或检查回复…','Preparing a terminology request or checking the response…')}</p><Button id="ai-terms-pause" variant="outline" onClick={onPause}>{tx('暂停提取','Pause extraction')}</Button></div>}
  {report?.detail&&<p id="ai-terms-detail" role="status">{aiMessage(report.detail,language)}</p>}
  {!ready&&<p role="status">{tx('请先保存设置并等待当前任务结束，再操作术语。','Save settings and wait for the current task to finish before editing the glossary.')}</p>}
  </section><section className="ai-card ai-glossary-editor"><header className="ai-section-heading"><div><span className="ai-kicker">02</span><h3>{tx('筛选与批量编辑','Filter & edit in bulk')}</h3></div><input className="ai-glossary-search" aria-label={tx('搜索术语','Search glossary')} placeholder={tx('搜索原文、译名或语境','Search source, target or context')} value={search} onChange={e=>setSearch(e.target.value)}/></header><div className="ai-glossary-selection">
  <div className="ai-actions">
   <Button id="ai-select-all-terms" size="sm" variant="outline" disabled={!ready||matching.length===0} onClick={()=>setSelected(new Set(matching.map(t=>t.id)))}>{tx('全选术语','Select all terms')}</Button>
   <Button id="ai-select-ai-terms" size="sm" variant="outline" disabled={!ready||candidates.length===0} onClick={()=>setSelected(new Set(candidates.map(t=>t.id)))}>{tx('全选 AI 候选','Select AI candidates')}</Button>
   <Button id="ai-clear-term-selection" size="sm" variant="ghost" disabled={selected.size===0} onClick={()=>setSelected(new Set())}>{tx('取消全选','Clear selection')}</Button>
   <Button id="ai-delete-terms" size="sm" variant="outline" disabled={!ready||selected.size===0} onClick={()=>setDeleting(true)}>{tx('删除所选','Delete selected')}</Button>
   <Button id="ai-undo-terms" size="sm" variant="outline" disabled={!ready} onClick={()=>onAction('undo')}>{tx('撤销','Undo')}</Button>
   <span role="status" id="ai-term-selection-count">{tx('已选','Selected')} {selected.size} / {matching.length}</span>
  </div>
  <div className="ai-actions" role="group" aria-label={tx('批量设置术语状态','Set glossary status in bulk')}>
   <label htmlFor="ai-term-bulk-status">{tx('将所选状态设为：','Set selected status to: ')}<select id="ai-term-bulk-status" value={bulkStatus} disabled={!ready||selected.size===0} onChange={e=>setBulkStatus(e.target.value)}>{Object.entries(labels).map(([value,label])=><option key={value} value={value}>{tx(...label)}</option>)}</select></label>
   <Button id="ai-apply-term-status" size="sm" disabled={!ready||selected.size===0} onClick={()=>onAction('setTermStatus',{...selection,status:bulkStatus})}>{tx('应用状态并保存','Apply status and save')}{selected.size>0?' ('+selected.size+')':''}</Button>
  </div>
  </div><details className="ai-help-details"><summary>{tx('批量操作说明','Bulk editing help')}</summary>
  <p>{tx('确认 AI 候选可用后，点击“全选 AI 候选”，选择“首选”，再应用状态并保存。首选和允许的术语会用于后续翻译；草稿留待复核。整批修改可一次撤销。','To use reviewed AI candidates, choose Select AI candidates, set Preferred, then apply and save. Preferred and admitted terms guide subsequent translations; drafts remain for review. Undo restores the entire batch.')}</p>
  <p>{tx('全选包含跨页的全部搜索结果；批量状态仅应用于所选词条。另存术语优先保存所选词条，未选择时保存整个术语库。','Select all includes search results across every page. Bulk status changes affect selected terms only. Save as exports selected terms, or the entire glossary when nothing is selected.')}</p>
  </details>
  <div className="ai-table-scroll"><table id="ai-term-table"><thead><tr>
   <th className="ai-select-cell"><input type="checkbox" aria-label={tx('选择本页术语','Select this page')} disabled={!ready||visible.length===0} checked={visible.length>0&&visible.every(t=>selected.has(t.id))} onChange={e=>togglePage(e.target.checked)}/></th>
   {[tx('原文','Source'),tx('译名','Target'),tx('状态','Status'),tx('语境','Context')].map(label=><th key={label}>{label}</th>)}</tr></thead>
   <tbody>{visible.map(term=><tr key={term.id} tabIndex={0} aria-selected={selected.has(term.id)} onClick={()=>ready&&onEdit({...term})} onKeyDown={e=>{if(e.key==='Enter'&&e.target===e.currentTarget&&ready)onEdit({...term})}}>
    <td onClick={e=>e.stopPropagation()}><input type="checkbox" aria-label={tx('选择术语：','Select term: ')+term.source} disabled={!ready} checked={selected.has(term.id)} onChange={()=>toggle(term.id)}/></td>
    <td>{term.source}<small>{term.category}{term.global?' · '+tx('全局','GLOBAL'):''}</small></td><td>{term.target}</td>
    <td>{labels[term.status]?tx(...labels[term.status]):term.status}{aiCandidate(term)&&<small>{tx('AI 候选','AI candidate')}</small>}</td><td>{term.context||term.definition}</td>
   </tr>)}</tbody></table></div>
  <div className="ai-actions"><Button size="sm" variant="outline" disabled={current===0} onClick={()=>setPage(current-1)}>{tx('上一页','Previous')}</Button><span>{current+1} / {pages} · {terms.length} {tx('个术语','terms')}</span><Button size="sm" variant="outline" disabled={current+1>=pages} onClick={()=>setPage(current+1)}>{tx('下一页','Next')}</Button></div>
  </section>
  <Dialog open={deleting} onOpenChange={setDeleting}><DialogContent><DialogHeader><DialogTitle>{tx('删除所选术语','Delete selected terms')}</DialogTitle><DialogDescription>{tx(`将删除 ${selected.size} 个词条；删除后可以撤销。`,`Delete ${selected.size} terms? This change can be undone.`)}</DialogDescription></DialogHeader><DialogFooter>
   <Button variant="outline" onClick={()=>setDeleting(false)}>{tx('取消','Cancel')}</Button><Button id="ai-confirm-delete-terms" disabled={!ready||selected.size===0} onClick={()=>{onAction('deleteTerms',selection);setDeleting(false)}}>{tx('删除','Delete')}</Button>
  </DialogFooter></DialogContent></Dialog>
 </div>;
}
