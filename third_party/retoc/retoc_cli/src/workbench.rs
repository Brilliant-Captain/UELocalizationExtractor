
use anyhow::{Result, Context, bail};
use clap::Parser;
use std::{path::PathBuf,io::{BufReader,BufWriter,Write},sync::Arc};
use retoc::{Config,FGuid,workbench_relative_path};
#[derive(Parser,Debug)]
pub struct Inspect { input: PathBuf }
#[derive(Parser,Debug)]
pub struct Extract { input: PathBuf, output: PathBuf }
fn open(input:&PathBuf,config:&Config)->Result<(repak::PakReader,BufReader<std::fs::File>)> {
    let mut file=BufReader::new(std::fs::File::open(input)?);
    let mut builder=repak::PakBuilder::new();
    if let Some(key)=config.aes_keys.get(&FGuid::default()) { builder=builder.key(key.0.clone()); }
    let pak=builder.reader(&mut file).context("PAK index: invalid key, corrupt data, or unsupported version")?;
    Ok((pak,file))
}
pub fn inspect(args:Inspect, config:Arc<Config>)->Result<()> {
    let (pak,mut file)=open(&args.input,&config)?;
    let encrypted=pak.encrypted_files();
    let mut paths=std::collections::HashSet::new();
    for entry in pak.files() {
        let path=workbench_relative_path(&format!("{}{}",pak.mount_point(),entry))?;
        if !paths.insert(path.to_string_lossy().to_lowercase()) { bail!("duplicate output path"); }
    }
    // Decode a representative encrypted entry before extraction when a key is supplied.
    if !config.aes_keys.is_empty() {
        if let Some(path)=encrypted.first() { pak.read_file(path,&mut file,&mut std::io::sink())?; }
    }
    println!("{}",serde_json::json!({"files":pak.files().len(),"encryptedIndex":pak.encrypted_index(),"encryptedData":!encrypted.is_empty(),"version":format!("{:?}",pak.version())}));
    Ok(())
}
pub fn extract(args:Extract, config:Arc<Config>)->Result<()> {
    let (pak,mut file)=open(&args.input,&config)?;
    if !pak.encrypted_files().is_empty() && config.aes_keys.is_empty() { bail!("AES_REQUIRED"); }
    let files=pak.files();
    let mut paths=std::collections::HashSet::new();
    let mut plan=Vec::new();
    for entry in &files {
        let path=workbench_relative_path(&format!("{}{}",pak.mount_point(),entry))?;
        if !paths.insert(path.to_string_lossy().to_lowercase()) { bail!("duplicate output path"); }
        plan.push((entry,args.output.join(path)));
    }
    for (n,(entry,path)) in plan.iter().enumerate() {
        std::fs::create_dir_all(path.parent().context("invalid output path")?)?;
        let mut writer=BufWriter::new(std::fs::File::create(path)?);
        pak.read_file(entry,&mut file,&mut writer)?;
        writer.flush()?;
        if n%100==0 || n+1==files.len() { println!("WB_PROGRESS {}/{}",n+1,files.len()); }
    }
    Ok(())
}
