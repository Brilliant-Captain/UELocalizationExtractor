#pragma once
#include <cstring>
#include <limits>

namespace scan {
using ReferenceIdentity = std::pair<std::wstring,std::wstring>;
struct ReferenceEntry { uint32_t hash; std::wstring text; };
struct ReferenceTable {
    std::filesystem::path path;
    unsigned version=0;
    std::map<ReferenceIdentity,ReferenceEntry> entries;
};
class CheckedLocresReader {
    std::vector<unsigned char> data;
public:
    size_t position=0;
    explicit CheckedLocresReader(std::filesystem::path const& path) {
        std::ifstream input(path,std::ios::binary|std::ios::ate);
        if(!input)throw std::runtime_error("Read baseline failed: "+utf8(path.wstring()));
        auto length=input.tellg();if(length<4)throw std::runtime_error("Baseline locres is empty or truncated");
        data.resize(static_cast<size_t>(length));input.seekg(0);input.read(reinterpret_cast<char*>(data.data()),data.size());
        if(!input)throw std::runtime_error("Read baseline failed");
    }
    size_t size() const{return data.size();}
    void require(size_t count) const{if(position>data.size()||count>data.size()-position)throw std::runtime_error("Truncated baseline locres");}
    template<class T> T read(){require(sizeof(T));T value;std::memcpy(&value,data.data()+position,sizeof(T));position+=sizeof(T);return value;}
    bool has_magic() const{return data.size()>=magic.size()&&std::equal(magic.begin(),magic.end(),data.begin());}
    void seek(size_t offset){if(offset>data.size())throw std::runtime_error("Invalid baseline offset");position=offset;}
    std::wstring string(){
        auto n=read<int32_t>();if(n==0)return {};
        uint64_t units=n<0?-static_cast<int64_t>(n):n;
        uint64_t width=n<0?2:1;
        if(units>size()/width)throw std::runtime_error("Invalid baseline string length");
        size_t bytes=static_cast<size_t>(units*width);require(bytes);
        for(size_t i=0;i<width;++i)if(data[position+bytes-1-i])throw std::runtime_error("Invalid baseline string terminator");
        std::wstring result;
        if(n<0){result.resize(static_cast<size_t>(units-1));if(!result.empty())std::memcpy(result.data(),data.data()+position,bytes-2);}
        else if(n>1){
            if(n-1>std::numeric_limits<int>::max())throw std::runtime_error("Baseline string too long");
            auto text=reinterpret_cast<const char*>(data.data()+position);
            auto count=MultiByteToWideChar(CP_UTF8,MB_ERR_INVALID_CHARS,text,n-1,nullptr,0);
            if(!count)throw std::runtime_error("Invalid baseline UTF-8 string");
            result.resize(count);MultiByteToWideChar(CP_UTF8,MB_ERR_INVALID_CHARS,text,n-1,result.data(),count);
        }
        position+=bytes;return result;
    }
    uint32_t count(size_t minimum_bytes){auto n=read<uint32_t>();if(n>(size()-position)/minimum_bytes)throw std::runtime_error("Invalid baseline entry count");return n;}
};
inline ReferenceTable read_reference(std::filesystem::path const& path){
    CheckedLocresReader reader(path);ReferenceTable table;table.path=std::filesystem::absolute(path);
    if(reader.has_magic()){reader.seek(magic.size());table.version=reader.read<uint8_t>();}
    if(table.version>3)throw std::runtime_error("Baseline locres supports versions 0, 1, 2 and 3");
    size_t table_end=reader.size();std::vector<std::wstring> strings;
    if(table.version>=1){
        auto offset=reader.read<int64_t>();if(offset<0||static_cast<uint64_t>(offset)>reader.size())throw std::runtime_error("Invalid baseline string pool offset");
        auto restore=reader.position;table_end=static_cast<size_t>(offset);
        if(table_end<restore)throw std::runtime_error("Invalid baseline string pool overlap");
        reader.seek(table_end);auto count=reader.count(table.version>=2?8:4);strings.reserve(count);
        for(uint32_t i=0;i<count;++i){strings.push_back(reader.string());if(table.version>=2)reader.read<int32_t>();}
        if(reader.position!=reader.size())throw std::runtime_error("Unexpected trailing baseline data");
        reader.seek(restore);
    }
    uint32_t expected_entries=0;if(table.version>=2)expected_entries=reader.read<uint32_t>();
    auto namespaces=reader.count(table.version>=2?12:8);uint64_t actual_entries=0;
    for(uint32_t i=0;i<namespaces;++i){
        if(table.version>=2)reader.read<uint32_t>();auto ns=reader.string();auto count=reader.count(table.version>=2?16:12);actual_entries+=count;
        for(uint32_t j=0;j<count;++j){
            if(table.version>=2)reader.read<uint32_t>();auto key=reader.string();auto hash=reader.read<uint32_t>();std::wstring text;
            if(table.version){auto index=reader.read<int32_t>();if(index<0||static_cast<size_t>(index)>=strings.size())throw std::runtime_error("Invalid baseline string index");text=strings[index];}
            else text=reader.string();
            ReferenceIdentity id{ns,key};auto previous=table.entries.find(id);
            if(previous!=table.entries.end()&&(previous->second.hash!=hash||previous->second.text!=text))throw std::runtime_error("Ambiguous duplicate namespace/key in baseline");
            table.entries[id]={hash,std::move(text)};
        }
    }
    if(reader.position!=table_end)throw std::runtime_error("Invalid baseline key table size");
    if(table.version>=2&&actual_entries!=expected_entries)throw std::runtime_error("Invalid baseline total entry count");
    return table;
}
inline void protect_reference(ReferenceTable const& reference,std::filesystem::path const& destination){
    if(std::filesystem::exists(destination)&&std::filesystem::equivalent(reference.path,destination))
        throw std::runtime_error("Output would overwrite the baseline locres; choose a different output name");
    auto a=reference.path.lexically_normal().wstring(),b=std::filesystem::absolute(destination).lexically_normal().wstring();
    std::transform(a.begin(),a.end(),a.begin(),towlower);std::transform(b.begin(),b.end(),b.begin(),towlower);
    if(a==b)throw std::runtime_error("Output would overwrite the baseline locres");
}
}
