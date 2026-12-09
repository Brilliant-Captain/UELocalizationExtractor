use fs_err as fs;
use std::collections::VecDeque;
use std::path::PathBuf;
use std::sync::{Arc, Condvar, Mutex};

pub struct PooledFileHandle {
    file: Option<fs::File>,
    pool: Arc<FilePoolInner>,
}

impl Drop for PooledFileHandle {
    fn drop(&mut self) {
        // return file handle to pool
        let mut state = self.pool.state.lock().unwrap();
        state.available_files.push_back(self.file.take().unwrap());
        self.pool.condvar.notify_one();
    }
}

impl PooledFileHandle {
    pub fn file(&mut self) -> &mut fs::File {
        self.file.as_mut().unwrap()
    }
}

struct PoolState {
    available_files: VecDeque<fs::File>,
    active_count: usize,
}

struct FilePoolInner {
    path: PathBuf,
    state: Mutex<PoolState>,
    max_handles: usize,
    condvar: Condvar,
}

pub struct FilePool {
    inner: Arc<FilePoolInner>,
}

impl FilePool {
    pub fn new<P: Into<PathBuf>>(path: P, max_handles: usize) -> std::io::Result<Self> {
        let path = path.into();
        // open file once to verify we can
        fs::File::open(&path)?;

        Ok(FilePool {
            inner: Arc::new(FilePoolInner {
                path,
                state: Mutex::new(PoolState { available_files: VecDeque::new(), active_count: 0 }),
                max_handles,
                condvar: Condvar::new(),
            }),
        })
    }

    pub fn acquire(&self) -> std::io::Result<PooledFileHandle> {
        let mut state = self.inner.state.lock().unwrap();

        loop {
            // grab an available handle if exists
            if let Some(file) = state.available_files.pop_front() {
                return Ok(PooledFileHandle { file: Some(file), pool: self.inner.clone() });
            }

            // open a new handle if max is not reached
            if state.active_count < self.inner.max_handles {
                let file = fs::File::open(&self.inner.path)?;
                state.active_count += 1;
                return Ok(PooledFileHandle { file: Some(file), pool: self.inner.clone() });
            }

            // must wait for an available handle
            state = self.inner.condvar.wait(state).unwrap();
        }
    }
}

/// Virtual UCAS address space. Partitions occupy fixed-size slots; the last slot may be shorter.
pub struct PartitionedReader<'a> {
    pools: &'a [FilePool],
    partition_size: u64,
    position: u64,
}
impl<'a> PartitionedReader<'a> {
    pub fn new(pools: &'a [FilePool], partition_size: u64) -> Self {
        Self { pools, partition_size: if pools.len()==1 { u64::MAX } else { partition_size }, position:0 }
    }
}
impl std::io::Seek for PartitionedReader<'_> {
    fn seek(&mut self, from:std::io::SeekFrom)->std::io::Result<u64> {
        use std::io::{Error,ErrorKind,SeekFrom};
        let next=match from {
            SeekFrom::Start(n)=>n as i128,
            SeekFrom::Current(n)=>self.position as i128+n as i128,
            SeekFrom::End(n)=>{
                let last=self.pools.last().ok_or_else(||Error::new(ErrorKind::InvalidData,"no UCAS partitions"))?;
                let mut f=last.acquire()?;
                (self.pools.len()-1) as i128*self.partition_size as i128+f.file().metadata()?.len() as i128+n as i128
            }
        };
        if next<0 || next>u64::MAX as i128 { return Err(Error::new(ErrorKind::InvalidInput,"invalid UCAS seek")); }
        self.position=next as u64;Ok(self.position)
    }
}
impl std::io::Read for PartitionedReader<'_> {
    fn read(&mut self, buffer:&mut [u8])->std::io::Result<usize> {
        use std::io::{Error,ErrorKind,Seek,SeekFrom};
        if buffer.is_empty(){return Ok(0);}
        if self.partition_size==0 {return Err(Error::new(ErrorKind::InvalidData,"zero UCAS partition size"));}
        let index=(self.position/self.partition_size) as usize;
        let offset=self.position%self.partition_size;
        let Some(pool)=self.pools.get(index) else {return Ok(0);};
        let mut file=pool.acquire()?;
        file.file().seek(SeekFrom::Start(offset))?;
        let length=buffer.len().min((self.partition_size-offset).min(usize::MAX as u64) as usize);
        let size=file.file().read(&mut buffer[..length])?;
        self.position+=size as u64;Ok(size)
    }
}
