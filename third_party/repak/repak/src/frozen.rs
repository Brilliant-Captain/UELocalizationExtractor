use std::{collections::BTreeMap,io};
use crate::{entry::{Entry,Block},Error};
fn invalid()->Error{io::Error::new(io::ErrorKind::InvalidData,"Invalid frozen PAK index").into()}
struct Image<'a>(&'a [u8]);
impl Image<'_>{
    fn bytes(&self,at:usize,n:usize)->Result<&[u8],Error>{self.0.get(at..at.checked_add(n).ok_or_else(invalid)?).ok_or_else(invalid)}
    fn u32(&self,at:usize)->Result<u32,Error>{Ok(u32::from_le_bytes(self.bytes(at,4)?.try_into().unwrap()))}
    fn u64(&self,at:usize)->Result<u64,Error>{Ok(u64::from_le_bytes(self.bytes(at,8)?.try_into().unwrap()))}
    fn pointer(&self,at:usize)->Result<usize,Error>{let delta=(self.u64(at)? as i64)>>1;let target=(at as i64).checked_add(delta).ok_or_else(invalid)?;usize::try_from(target).map_err(|_|invalid())}
    fn array(&self,at:usize,stride:usize)->Result<(usize,usize),Error>{let n=self.u32(at+8)? as usize;if self.u32(at+12)? as usize!=n||n>self.0.len()/stride.max(1){return Err(invalid());}let start=self.pointer(at)?;self.bytes(start,n.checked_mul(stride).ok_or_else(invalid)?)?;Ok((start,n))}
    fn string(&self,at:usize)->Result<String,Error>{let (start,n)=self.array(at,2)?;if n==0{return Ok(String::new());}let chars=self.bytes(start,n*2)?.chunks_exact(2).map(|p|u16::from_le_bytes([p[0],p[1]])).collect::<Vec<_>>();if chars.last()!=Some(&0){return Err(invalid());}String::from_utf16(&chars[..n-1]).map_err(|_|invalid())}
    fn map(&self,at:usize,stride:usize)->Result<Vec<usize>,Error>{let (start,n)=self.array(at,stride)?;let bits=self.pointer(at+16)?;if (self.u32(at+24)? as usize)<n{return Err(invalid());}let mut items=Vec::new();for i in 0..n{if self.u32(bits+(i/32)*4)?&(1<<(i%32))!=0{items.push(start+i*stride);}}Ok(items)}
}
pub(crate) fn read(bytes:&[u8])->Result<(String,BTreeMap<String,Entry>),Error>{
    let image=Image(bytes);let mount=image.string(0)?;let (entries,n)=image.array(16,80)?;let mut result=BTreeMap::new();
    for directory in image.map(32,80)?{let dir=image.string(directory)?;
        for file in image.map(directory+16,32)?{
            let filename=image.string(file)?;let index=image.u32(file+16)? as usize;if index>=n{return Err(invalid());}let at=entries+index*80;
            let (blocks,count)=image.array(at+48,16)?;let mut ranges=Vec::new();for i in 0..count{ranges.push(Block{start:image.u64(blocks+i*16)?,end:image.u64(blocks+i*16+8)?});}
            let method=image.u32(at+68)?;let flags=image.bytes(at+72,1)?[0];if flags&2!=0{continue;}
            let entry=Entry{offset:image.u64(at)?,compressed:image.u64(at+8)?,uncompressed:image.u64(at+16)?,compression_slot:method.checked_sub(1),timestamp:None,hash:None,blocks:if count>0{Some(ranges)}else{None},flags,encryption_iv:None,compression_block_size:image.u32(at+64)?};
            let name=format!("{}{}",dir.strip_prefix('/').unwrap_or(&dir),filename);if result.insert(name,entry).is_some(){return Err(invalid());}
        }
    }Ok((mount,result))
}
