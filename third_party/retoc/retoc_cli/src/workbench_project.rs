//! Workbench batch FString rebuilding and verified PAK packing.
//! Format-driven: no game names, fixed game offsets, or executable changes.
use anyhow::{bail,Context,Result};
use clap::{Parser,ValueEnum};
use serde::Deserialize;
use std::{path::{Path,PathBuf},io::{Cursor,BufReader,BufWriter,Seek,SeekFrom,Write},sync::Arc};
use retoc::{Config,workbench_relative_path,legacy_asset::{FLegacyPackageHeader,FObjectExport},version::EngineVersion};

#[derive(Parser,Debug)]
pub struct Rebuild { request:PathBuf }
#[derive(Deserialize)]
#[serde(rename_all="camelCase")]
struct Edit { offset:usize, source:String, translation:String }
#[derive(Deserialize)]
#[serde(rename_all="camelCase")]
struct Request { input:PathBuf, output:Option<PathBuf>, edits:Vec<Edit>, version:Option<String> }
fn u32at(b:&[u8],at:usize)->Result<u32>{Ok(u32::from_le_bytes(b.get(at..at+4).context("truncated header")?.try_into()?))}
fn u64at(b:&[u8],at:usize)->Result<u64>{Ok(u64::from_le_bytes(b.get(at..at+8).context("truncated header")?.try_into()?))}
fn fstring(b:&[u8],at:usize)->Result<(String,usize)>{
 let n=u32at(b,at)? as i32;let width=if n<0 {2}else{1};let len=n.unsigned_abs() as usize;
 if len==0 {return Ok((String::new(),at+4));}
 if len>1_000_000 {bail!("FString exceeds budget");}
 let end=at.checked_add(4+len*width).context("FString range")?;
 let data=b.get(at+4..end).context("FString bounds")?;
 if data[data.len()-width..].iter().any(|c|*c!=0){bail!("FString terminator");}
 let s=if width==1 {String::from_utf8(data[..data.len()-1].to_vec())?}else{String::from_utf16(&data[..data.len()-2].chunks_exact(2).map(|x|u16::from_le_bytes([x[0],x[1]])).collect::<Vec<_>>())?};
 if s.contains('\0'){bail!("embedded NUL");} Ok((s,end))
}
fn packed(s:&str)->Vec<u8>{
 if s.is_ascii(){let mut b=((s.len()+1) as i32).to_le_bytes().to_vec();b.extend(s.as_bytes());b.push(0);b}
 else {let units=s.encode_utf16().collect::<Vec<_>>();let mut b=(-((units.len()+1) as i32)).to_le_bytes().to_vec();for ch in units {b.extend(ch.to_le_bytes());}b.extend([0,0]);b}
}
struct Export { start:usize, size:usize, size_at:usize, offset_at:usize, absolute:bool }
fn perform(args:Rebuild)->Result<()>{
 let req:Request=serde_json::from_slice(&std::fs::read(args.request)?)?;
 if req.edits.is_empty(){bail!("No translated edits");}
 let input=req.input;let data=std::fs::read(&input)?;
 let mut header_path=input.clone();let mut header=data.clone();let mut body=data.clone();
 let mut floor=0usize;let mut exports=Vec::new();let mut bulk_pos=None;let format;
 if u32at(&data,0)?==0 && input.extension().is_some_and(|s|s=="uasset"||s=="umap"){
  format="Zen exports (72-byte records)";
  floor=u32at(&data,4)? as usize;let start=u32at(&data,32)? as usize;let end=u32at(&data,52)? as usize;
  if !(64<=start && start<end && end==u32at(&data,36)? as usize && end==u32at(&data,56)? as usize && end<=floor && floor<=data.len()) || (end-start)%72!=0 {bail!("Unsupported Zen layout");}
  let mut next=0usize;
  for at in (start..end).step_by(72){
   let off=usize::try_from(u64at(&data,at)?)?;let size=usize::try_from(u64at(&data,at+8)?)?;
   if off!=next||size>data.len()-floor-next{bail!("Invalid Zen export range");}
   exports.push(Export{start:floor+off,size,size_at:at+8,offset_at:at,absolute:false});next+=size;
  }
 }else{
  format="Legacy unversioned property exports";
  let split=input.extension().is_some_and(|s|s=="uexp");
  if split {header_path=input.with_extension("uasset");if !header_path.exists(){header_path=input.with_extension("umap");}header=std::fs::read(&header_path).context("Paired uasset/umap header required")?;}
  let version=req.version.as_deref().filter(|s|!s.is_empty()).map(|s|EngineVersion::from_str(s,false).map_err(anyhow::Error::msg)).transpose()?.map(|v|v.package_file_version());
  let parsed=FLegacyPackageHeader::deserialize(&mut Cursor::new(&header),version)?;
  if !parsed.summary.uses_unversioned_property_serialization(){bail!("Tagged-property assets need a property-aware adapter; raw variable-length replacement is not supported");}
  if !parsed.cell_exports.is_empty()||!parsed.data_resources.is_empty(){bail!("Cell/data-resource payloads need a dedicated adapter");}
  for ext in ["ubulk","uptnl","m.ubulk"] {if header_path.with_extension(ext).exists(){bail!("Bulk payload companions need a dedicated offset adapter");}}
  let hs=usize::try_from(parsed.summary.versioning_info.total_header_size)?;
  if hs>header.len(){bail!("Invalid legacy header size");}
  if split {if header.len()!=hs {bail!("Legacy header has unknown trailing data");}body=data.clone();}
  else {body=header.clone();floor=hs;}
  let mut cur=Cursor::new(&header);cur.seek(SeekFrom::Start(parsed.summary.exports.offset.try_into()?))?;
  let mut ordered=Vec::new();
  for _ in &parsed.exports{
   let at=cur.position() as usize;let e=FObjectExport::deserialize(&mut cur,&parsed.summary)?;
   let off=usize::try_from(e.serial_offset)?;let size=usize::try_from(e.serial_size)?;
   if off<hs{bail!("Invalid export offset");}
   let relative=if split {off-hs}else{off};
   if relative>body.len()||size>body.len()-relative{bail!("Export bounds");}
   if e.script_serialization_start_offset!=0||e.script_serialization_end_offset!=0{bail!("Script-relative offsets need a dedicated adapter");}
   ordered.push(Export{start:relative,size,size_at:at+28,offset_at:at+36,absolute:true});
  }
  ordered.sort_by_key(|e|e.start);let mut next=if split {0}else{hs};
  for e in &ordered{if e.start!=next{bail!("Non-contiguous legacy exports");}next+=e.size;}
  exports=ordered;
  if parsed.summary.bulk_data_start_offset!=0{
   let needle=parsed.summary.bulk_data_start_offset.to_le_bytes();
   let positions=header[..hs.min(parsed.summary.exports.offset as usize)].windows(8).enumerate().filter(|(_,s)|*s==needle).map(|(i,_)|i).collect::<Vec<_>>();
   if positions.len()!=1{bail!("Ambiguous bulk-data boundary in summary");}
   bulk_pos=Some((positions[0],parsed.summary.bulk_data_start_offset));
  }
 }
 if exports.is_empty(){bail!("No serialized exports");}
 let mut edits=req.edits;edits.sort_by_key(|e|e.offset);
 for pair in edits.windows(2){if pair[0].offset==pair[1].offset{bail!("Duplicate edit offset");}}
 let mut groups=vec![Vec::<(usize,usize,Vec<u8>)>::new();exports.len()];
 for (n,e) in edits.iter().enumerate(){
  let (text,end)=fstring(&body,e.offset)?;if text!=e.source{bail!("Source differs at offset {}",e.offset);}
  if e.translation.is_empty()||e.translation.contains('\0'){bail!("Invalid translation");}
  let group=exports.iter().position(|x|x.start<=e.offset && end<=x.start+x.size).context("Edit is outside one export")?;
  groups[group].push((n,end,packed(&e.translation)));
 }
 let begin=exports[0].start;let mut output=body[..begin].to_vec();let mut changes=Vec::new();let mut new_header=header.clone();
 for (i,e) in exports.iter().enumerate(){
  let start=output.len();let mut pos=e.start;
  for (n,end,replacement) in &groups[i]{
   let edit=&edits[*n];if edit.offset<pos{bail!("Overlapping edits");}
   output.extend(&body[pos..edit.offset]);let new_offset=output.len();output.extend(replacement);pos=*end;
   changes.push((*n,new_offset,*end));
  }
  output.extend(&body[pos..e.start+e.size]);let size=output.len()-start;
  let off=if e.absolute {if input==header_path {start}else{start+header.len()}}else{start-floor};
  new_header[e.size_at..e.size_at+8].copy_from_slice(&(size as u64).to_le_bytes());
  new_header[e.offset_at..e.offset_at+8].copy_from_slice(&(off as u64).to_le_bytes());
 }
 let end=exports.last().unwrap().start+exports.last().unwrap().size;
 output.extend(&body[end..]);let delta=output.len() as i64-body.len() as i64;
 if let Some((at,old))=bulk_pos {new_header[at..at+8].copy_from_slice(&(old+delta).to_le_bytes());}
 let inline=input==header_path;
 if inline {output[..begin].copy_from_slice(&new_header[..begin]);}
 let mut inverse=output.clone();
 for (n,at,old_end) in changes.iter().rev(){
  let (text,end)=fstring(&inverse,*at)?;if text!=edits[*n].translation{bail!("Translation readback differs");}
  inverse.splice(*at..end,body[edits[*n].offset..*old_end].iter().copied());
 }
 if inline {inverse[..begin].copy_from_slice(&body[..begin]);}
 if inverse!=body{bail!("Reverse reconstruction differs");}
 if std::fs::read(&input)?!=data || (!inline&&std::fs::read(&header_path)?!=header){bail!("Source changed during rebuild");}
 if let Some(dest)=req.output{
  if dest.exists(){bail!("Output already exists");} std::fs::create_dir_all(dest.parent().context("output parent")?)?;
  std::fs::write(&dest,&output)?;
  if !inline {let ext=header_path.extension().context("header extension")?;let hd=dest.with_extension(ext);if hd.exists(){bail!("Output header exists");}std::fs::write(hd,new_header)?;}
 }
 println!("{}",serde_json::json!({"format":format,"edits":edits.len(),"reverseIdentical":true,"inputBytes":body.len(),"outputBytes":output.len()})); Ok(())
}
pub fn rebuild(a:Rebuild,_:Arc<Config>)->Result<()>{perform(a)}

#[derive(Parser,Debug)]
pub struct Pack { input:PathBuf, output:PathBuf, #[arg(long,default_value="V11")] version:repak::Version, #[arg(long)] encrypt:bool, #[arg(long,default_value="00000000000000000000000000000000")] key_guid:String }
fn files(root:&Path,dir:&Path,out:&mut Vec<(String,PathBuf)>)->Result<()>{
 for e in std::fs::read_dir(dir)?{let e=e?;let p=e.path();let m=e.file_type()?;
  if m.is_symlink(){bail!("Linked input file");}
  if m.is_dir(){files(root,&p,out)?;}else if m.is_file(){let name=p.strip_prefix(root)?.to_string_lossy().replace('\\',"/");workbench_relative_path(&name)?;out.push((name,p));}
 }Ok(())
}
pub fn pack(a:Pack,config:Arc<Config>)->Result<()>{
 if a.output.exists(){bail!("PAK output already exists");}
 let mut plan=Vec::new();files(&a.input,&a.input,&mut plan)?;plan.sort();
 let key=if a.encrypt {Some(config.aes_keys.values().next().context("AES key required on stdin")?.0.clone())}else{None};
 let guid=crate::workbench_audio::guid(&a.key_guid)?;
 let mut builder=repak::PakBuilder::new();if let Some(k)=&key {builder=builder.key(k.clone());}
 let mut writer=builder.writer(BufWriter::new(std::fs::File::create(&a.output)?),a.version,"../../../".to_owned(),None);
 if a.encrypt {writer=writer.with_encryption(guid)?;}

 for (name,path) in &plan{writer.write_file(name,false,std::fs::read(path)?)?;}writer.write_index()?.flush()?;
 let mut file=BufReader::new(std::fs::File::open(&a.output)?);let mut builder=repak::PakBuilder::new();if let Some(k)=&key {builder=builder.key(k.clone());}let pak=builder.reader(&mut file)?;
 if pak.encrypted_index()!=a.encrypt||a.encrypt&&pak.encrypted_files().len()!=plan.len(){bail!("PAK encryption coverage differs");}
 if pak.files().len()!=plan.len(){bail!("PAK file count differs");}
 for (name,path) in &plan {if pak.get(name,&mut file)?!=std::fs::read(path)?{bail!("PAK readback differs");}}
 println!("{}",serde_json::json!({"files":plan.len(),"encrypted":a.encrypt,"readbackVerified":true}));Ok(())
}


#[derive(Parser,Debug)]
pub struct ZenPack { source:PathBuf, input:PathBuf, originals:PathBuf, output:PathBuf }
pub fn zen_pack(a:ZenPack,config:Arc<Config>)->Result<()>{
 use retoc::{iostore,iostore::IoStoreTrait,iostore_writer::IoStoreWriter,EIoChunkType,UEPath};
 if a.output.exists()||a.output.with_extension("ucas").exists()||a.output.with_extension("pak").exists(){bail!("Package output exists");}
 let source=iostore::open(&a.source,config)?;
 let version=source.container_file_version().context("missing TOC version")?;
 let hv=source.container_header_version().context("missing container header version")?;
 let mut plan=Vec::new();files(&a.input,&a.input,&mut plan)?;let all_paths:std::collections::HashSet<_>=plan.iter().map(|(n,_)|n.clone()).collect();plan.retain(|(n,_)|n.ends_with(".uasset")||n.ends_with(".umap"));if plan.is_empty(){bail!("No Zen assets");}
 let mut used_paths=std::collections::HashSet::new();
 let path_map:std::collections::HashMap<_,_>=source.chunks().filter_map(|c|c.path().map(|p|(p.trim_start_matches("../../../").to_owned(),c))).collect();
 let mut writer=IoStoreWriter::new(&a.output,version,Some(hv),"../../../".into())?;
 let mut expected=Vec::new();
 for (name,file) in &plan{
  if !name.ends_with(".uasset")&&!name.ends_with(".umap"){bail!("Raw Zen packaging expects assets only");}
  let chunk=path_map.get(name).with_context(||format!("Source path missing: {name}"))?;
  if chunk.id().get_chunk_type()!=EIoChunkType::ExportBundleData{bail!("Not a package export");}
  chunk.container().workbench_patch_metadata_check()?;
  let original=std::fs::read(a.originals.join(workbench_relative_path(name)?))?;
  if chunk.read()?!=original{bail!("Original container differs from project input: {name}");}
  let store=chunk.container().package_store_entry(retoc::FPackageId(chunk.id().get_chunk_id())).context("Missing original dependencies")?;
  used_paths.insert(name.clone());
  let bytes=std::fs::read(file)?;
  writer.write_package_chunk(chunk.id(),Some(UEPath::new(&format!("../../../{name}"))),&bytes,&store)?;
  expected.push((chunk.id(),bytes,Some(store.clone())));
  // Preserve all payload companions for this package from the source container.
  for companion in chunk.container().chunks().filter(|c|c.id().get_chunk_id()==chunk.id().get_chunk_id()&&c.id()!=chunk.id()){
   let original=companion.read()?;let path=companion.path();let mut bytes=original.clone();
   if let Some(p)=&path {let name=p.trim_start_matches("../../../");if all_paths.contains(name){
    let relative=workbench_relative_path(name)?;
    if std::fs::read(a.originals.join(&relative))?!=original {bail!("Original companion changed: {name}");}
    bytes=std::fs::read(a.input.join(relative))?;used_paths.insert(name.to_owned());
   }}
   writer.write_chunk(companion.id(),path.as_deref().map(UEPath::new),&bytes)?;
   expected.push((companion.id(),bytes,None));
  }
 }
 if used_paths!=all_paths {bail!("Unmatched replacement companion");}
 writer.finalize()?;
 let result=iostore::open(&a.output,Arc::new(Config::default()))?;
 for (id,bytes,store) in expected{
  if result.read(id)?!=bytes{bail!("IoStore readback differs");}
  if let Some(s)=store{
   let actual=result.package_store_entry(retoc::FPackageId(id.get_chunk_id())).context("Output dependencies missing")?;
   if actual.imported_packages!=s.imported_packages||actual.shader_map_hashes!=s.shader_map_hashes{bail!("Output dependencies differ");}
  }
 }
 repak::PakBuilder::new().writer(BufWriter::new(std::fs::File::create(a.output.with_extension("pak"))?),repak::Version::V11,"../../../".into(),None).write_index()?.flush()?;
 println!("{}",serde_json::json!({"assets":plan.len(),"readbackVerified":true,"dependenciesVerified":true}));Ok(())
}
