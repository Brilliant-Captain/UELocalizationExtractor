use std::{collections::BTreeMap,io::{self,Cursor,Read}};
use byteorder::{ReadBytesExt,LE};
use crate::{ext::ReadExt,Error,Version};
type Directories=BTreeMap<String,BTreeMap<String,u32>>;
fn invalid()->Error { io::Error::new(io::ErrorKind::InvalidData,"Invalid PAK directory index").into() }
fn count(c:&mut Cursor<&[u8]>)->Result<usize,Error>{let n=c.read_u32::<LE>()? as usize;if n>c.get_ref().len(){return Err(invalid());}Ok(n)}
fn array(c:&mut Cursor<&[u8]>,n:usize)->Result<Vec<u32>,Error>{if n>c.get_ref().len()/4{return Err(invalid());}(0..n).map(|_|Ok(c.read_u32::<LE>()?)).collect()}
pub(crate) fn read(data:&[u8],version:Version)->Result<Directories,Error>{
    let mut c=Cursor::new(data);let mut dirs=Directories::new();
    if version<Version::V13||data.get(..4)!=Some(&0x50464451u32.to_le_bytes()){
        for _ in 0..count(&mut c)?{
            let name=c.read_string()?;let mut files=BTreeMap::new();
            for _ in 0..count(&mut c)? {let file=c.read_string()?;let offset=c.read_u32::<LE>()?;if files.insert(file,offset).is_some(){return Err(invalid());}}
            if dirs.insert(name,files).is_some(){return Err(invalid());}
        }return Ok(dirs);
    }
    c.read_u32::<LE>()?;let nd=count(&mut c)?;let nf=count(&mut c)?;let interval=count(&mut c)?;
    if interval==0{return Err(invalid());}
    let db=count(&mut c)?;let fb=count(&mut c)?;let hashes=count(&mut c)?;c.read_u32::<LE>()?;
    let anchors=nd.div_ceil(interval);
    array(&mut c,hashes.checked_mul(2).ok_or_else(invalid)?)?;array(&mut c,hashes)?;
    let anchor_offsets=array(&mut c,anchors+1)?;let starts=array(&mut c,nd+1)?;let offsets=array(&mut c,nf+1)?;let locations=array(&mut c,nf)?;
    if starts.first()!=Some(&0)||starts.last()!=Some(&(nf as u32))||offsets.first()!=Some(&0)||offsets.last()!=Some(&(fb as u32))||starts.windows(2).any(|p|p[0]>p[1])||offsets.windows(2).any(|p|p[0]>p[1])||anchor_offsets.windows(2).any(|p|p[0]>p[1])||anchor_offsets.last().copied().unwrap_or(0)>db as u32{return Err(invalid());}
    let dir_blob=c.read_len(db)?;let file_blob=c.read_len(fb)?;let mut dc=Cursor::new(dir_blob.as_slice());let mut previous=Vec::new();
    for i in 0..nd{
        let pos=dc.position();let shared=count(&mut dc)?;let suffix=count(&mut dc)?;
        if shared>previous.len()||(i%interval==0&&(shared!=0||anchor_offsets[i/interval] as u64!=pos)){return Err(invalid());}
        previous.truncate(shared);let mut bytes=vec![0;suffix];dc.read_exact(&mut bytes)?;previous.extend(bytes);
        let name=String::from_utf8(previous.clone()).map_err(|_|invalid())?;let mut files=BTreeMap::new();
        for j in starts[i] as usize..starts[i+1] as usize{
            let bytes=file_blob.get(offsets[j] as usize..offsets[j+1] as usize).ok_or_else(invalid)?;
            let filename=String::from_utf8(bytes.to_vec()).map_err(|_|invalid())?;
            if files.insert(filename,locations[j]).is_some(){return Err(invalid());}
        }
        if dirs.insert(name,files).is_some(){return Err(invalid());}
    }
    if dc.position()!=db as u64{return Err(invalid());}Ok(dirs)
}
