use anyhow::{bail,Context,Result};
use clap::Parser;
use serde::Deserialize;
use std::{path::{Path,PathBuf},sync::Arc};
use retoc::iostore::IoStoreTrait;
use retoc::{Config,workbench_relative_path,iostore};

pub fn guid(value:&str)->Result<u128>{
 let text=value.replace('-',"");if text.len()!=32||!text.bytes().all(|c|c.is_ascii_hexdigit()){bail!("Key GUID must contain 32 hexadecimal digits");}
 let mut bytes=[0u8;16];for i in 0..4{bytes[i*4..i*4+4].copy_from_slice(&u32::from_str_radix(&text[i*8..i*8+8],16)?.to_le_bytes());}Ok(u128::from_le_bytes(bytes))
}
#[derive(Parser,Debug)]pub struct Extract{request:PathBuf}
#[derive(Deserialize)]struct Request{input:PathBuf,output:PathBuf,#[serde(default)]filter:String,waves:Vec<String>}
pub fn extract(args:Extract,config:Arc<Config>)->Result<()>{
 let request:Request=serde_json::from_slice(&std::fs::read(args.request)?)?;
 if request.output.exists()||request.waves.is_empty()||request.waves.len()>5000{bail!("Choose a new output and 1-5000 WAV files");}
 let source=iostore::open(&request.input,config)?;
 let paths:std::collections::HashMap<_,_>=source.chunks().filter_map(|c|c.path().map(|p|(p.trim_start_matches("../../../").to_owned(),c))).collect();
 let filter=request.filter.trim_matches('/').to_ascii_lowercase();
 let mut rows=Vec::new();let mut used=std::collections::HashSet::new();
 for wav in &request.waves{
  workbench_relative_path(wav)?;if !wav.to_ascii_lowercase().ends_with(".wav"){bail!("Expected a WAV path");}
  let suffix=Path::new(wav).with_extension("uasset").to_string_lossy().replace('\\',"/").to_ascii_lowercase();
  let found:Vec<_>=paths.keys().filter(|p|{let p=p.to_ascii_lowercase();(filter.is_empty()||p.starts_with(&(filter.clone()+"/")))&&(p==suffix||p.ends_with(&("/".to_owned()+&suffix)))}).take(2).collect();
  if found.len()!=1{rows.push(serde_json::json!({"wav":wav,"path":"","error":if found.is_empty(){"No matching source asset"}else{"Ambiguous source path; set the asset prefix"}}));continue;}
  let path=found[0];let bulk=Path::new(path).with_extension("ubulk").to_string_lossy().replace('\\',"/");
  if !paths.contains_key(&bulk){rows.push(serde_json::json!({"wav":wav,"path":path,"error":"Streaming UBULK companion is missing"}));continue;}
  if !used.insert(path.clone()){bail!("Duplicate replacement target");}
  let package=paths.get(path).context("Asset disappeared")?;package.container().workbench_patch_metadata_check()?;
  for name in [path.as_str(),bulk.as_str()]{
   let chunk=paths.get(name).context("Companion disappeared")?;let data=chunk.read()?;
   if data.len()>256*1024*1024{bail!("Audio resource exceeds 256 MiB");}
   let target=request.output.join(workbench_relative_path(name)?);std::fs::create_dir_all(target.parent().context("Asset parent")?)?;std::fs::write(target,data)?;
  }
  rows.push(serde_json::json!({"wav":wav,"path":path,"error":""}));
 }
 std::fs::create_dir_all(&request.output)?;
 std::fs::write(request.output.join("audio-plan.json"),serde_json::to_vec(&rows)?)?;
 println!("{}",serde_json::json!({"entries":rows.len(),"matched":used.len()}));Ok(())
}

#[derive(Parser,Debug)]pub struct Protect{input:PathBuf,output:PathBuf,#[arg(long,default_value="00000000000000000000000000000000")]key_guid:String}
pub fn protect(a:Protect,config:Arc<Config>)->Result<()>{
 use retoc::{iostore_writer::IoStoreWriter,EIoChunkType,FPackageId,UEPath,FGuid,ser::Readable};
 if a.output.exists()||a.output.with_extension("ucas").exists(){bail!("Protection output already exists");}
 let key=config.aes_keys.values().next().context("AES key required on stdin")?.clone();
 let guid=FGuid::de(&mut std::io::Cursor::new(guid(&a.key_guid)?.to_le_bytes()))?;
 let source=iostore::open(&a.input,Arc::new(Config::default()))?;
 let mut writer=IoStoreWriter::new(&a.output,source.container_file_version().context("Missing container version")?,Some(source.container_header_version().context("Missing package header")?),"../../../".into())?.with_encryption(key,guid);
 let mut expected=Vec::new();
 for chunk in source.chunks(){
  if chunk.id().get_chunk_type()==EIoChunkType::ContainerHeader{continue;}
  let data=chunk.read()?;let path=chunk.path();
  if chunk.id().get_chunk_type()==EIoChunkType::ExportBundleData{
   chunk.container().workbench_patch_metadata_check()?;
   let store=chunk.container().package_store_entry(FPackageId(chunk.id().get_chunk_id())).context("Package dependencies missing")?;
   writer.write_package_chunk(chunk.id(),path.as_deref().map(UEPath::new),&data,&store)?;
  }else{writer.write_chunk(chunk.id(),path.as_deref().map(UEPath::new),&data)?;}
  expected.push((chunk.id(),data));
 }
 writer.finalize()?;let output=iostore::open(&a.output,config)?;
 for (id,data) in &expected{if output.read(*id)?!=*data{bail!("Encrypted IoStore readback differs");}}
 println!("{}",serde_json::json!({"chunks":expected.len(),"encrypted":true,"readbackVerified":true}));Ok(())
}

#[derive(Parser,Debug)]pub struct Index{input:PathBuf,output:PathBuf,#[arg(long,default_value="")]prefix:String}
pub fn index(a:Index,config:Arc<Config>)->Result<()>{
 if a.output.exists(){bail!("Audio index output already exists");}
 let source=iostore::open(&a.input,config)?;
 let chunks:std::collections::HashMap<_,_>=source.chunks().filter_map(|c|c.path().map(|p|(p.trim_start_matches("../../../").to_owned(),c))).collect();
 let prefix=a.prefix.trim_matches('/').to_ascii_lowercase();let mut paths:Vec<_>=chunks.keys().filter(|p|prefix.is_empty()||p.to_ascii_lowercase().starts_with(&(prefix.clone()+"/"))).collect();paths.sort();
 std::fs::create_dir_all(&a.output)?;let mut rows=Vec::new();let mut scanned=0;
 for path in paths{
  let ext=Path::new(path).extension().unwrap_or_default().to_string_lossy().to_ascii_lowercase();
  if !["uasset","wav","ogg","opus","flac","mp3","wem","bnk","binka"].contains(&ext.as_str()){continue;}
  scanned+=1;if scanned%200==0{eprintln!("Scanning audio assets: {scanned}");}let chunk=chunks[path];let data=chunk.read_prefix(1024*1024)?;
  if ext=="uasset"&&!data.windows(4).any(|x|x==b"ABEU"||x==b"OggS")&&!data.windows(9).any(|x|x==b"SoundWave"){continue;}
  let dest=a.output.join(workbench_relative_path(path)?);std::fs::create_dir_all(dest.parent().context("Audio parent")?)?;std::fs::write(dest,&data)?;
  let bulk=Path::new(path).with_extension("ubulk").to_string_lossy().replace('\\',"/");
  rows.push(serde_json::json!({"path":path,"bytes":chunk.size(),"bulkBytes":chunks.get(&bulk).map(|c|c.size()).unwrap_or(0)}));
  if rows.len()>20000{bail!("Audio library exceeds 20000 entries; narrow the source folder or prefix");}
 }
 std::fs::write(a.output.join("index.json"),serde_json::to_vec(&rows)?)?;println!("{}",serde_json::json!({"scanned":scanned,"audio":rows.len()}));Ok(())
}
#[derive(Parser,Debug)]pub struct ReadAudio{input:PathBuf,output:PathBuf,#[arg(long)]path:String}
pub fn read_audio(a:ReadAudio,config:Arc<Config>)->Result<()>{
 if a.output.exists(){bail!("Audio preview output already exists");}workbench_relative_path(&a.path)?;
 let source=iostore::open(&a.input,config)?;
 let paths:std::collections::HashMap<_,_>=source.chunks().filter_map(|c|c.path().map(|p|(p.trim_start_matches("../../../").to_owned(),c))).collect();
 if !paths.contains_key(&a.path){bail!("Audio source path changed; scan again");}
 for name in [a.path.clone(),Path::new(&a.path).with_extension("ubulk").to_string_lossy().replace('\\',"/")]{
  if let Some(chunk)=paths.get(&name){if chunk.size()>256*1024*1024{bail!("Audio source exceeds 256 MiB");}let dest=a.output.join(workbench_relative_path(&name)?);std::fs::create_dir_all(dest.parent().context("Audio parent")?)?;std::fs::write(dest,chunk.read()?)?;}
 }
 Ok(())
}
