#pragma once
namespace config_scan {
inline bool enabled=true;
inline std::vector<FText> texts;
struct File {std::wstring path;size_t matches=0;};
inline std::vector<File> files;
inline int hex(wchar_t c){if(c>=L'0'&&c<=L'9')return c-L'0';if(c>=L'a'&&c<=L'f')return c-L'a'+10;if(c>=L'A'&&c<=L'F')return c-L'A'+10;return -1;}
inline std::optional<std::pair<std::array<std::wstring,3>,size_t>> parse(std::wstring_view data,size_t start,bool narrow){
    size_t p=start+9;auto spaces=[&](){while(p<data.size()&&(data[p]==L' '||data[p]==L'\t'||data[p]==L'\r'||data[p]==L'\n'))++p;};
    spaces();if(p==data.size()||data[p++]!=L'(')return std::nullopt;
    std::array<std::wstring,3> fields;
    for(size_t f=0;f<3;++f){
        spaces();if(p==data.size()||data[p++]!=L'"')return std::nullopt;std::wstring raw;
        bool closed=false;
        while(p<data.size()&&p-start<131072){auto c=data[p++];if(!c)return std::nullopt;if(c==L'"'){closed=true;break;}
            if(c==L'\\'){if(p==data.size())return std::nullopt;raw+=c;raw+=data[p++];}else raw+=c;
        }
        if(!closed)return std::nullopt;
        if(narrow){std::string bytes;for(auto c:raw)bytes+=static_cast<char>(c);auto converted=decode_utf8_text(bytes.data(),bytes.size());if(!converted)return std::nullopt;raw=*converted;}
        std::wstring result;
        for(size_t i=0;i<raw.size();++i){
            auto c=raw[i];if(c!=L'\\'){result+=c;continue;}if(++i==raw.size())return std::nullopt;c=raw[i];
            switch(c){case L'n':result+=L'\n';break;case L'r':result+=L'\r';break;case L't':result+=L'\t';break;case L'"':case L'\\':result+=c;break;
            case L'u':case L'x':{size_t count=c==L'u'?4:0;unsigned value=0,digits=0;while(i+1<raw.size()&&hex(raw[i+1])>=0&&digits<(count?count:4)){value=value*16+hex(raw[++i]);++digits;}if(!digits||(count&&digits!=count)||value==0)return std::nullopt;result+=static_cast<wchar_t>(value);break;}
            default:return std::nullopt;}
        }
        if(result.find(L'\0')!=std::wstring::npos)return std::nullopt;
        fields[f]=std::move(result);spaces();if(p==data.size()||data[p++]!=(f<2?L',':L')'))return std::nullopt;
    }
    if(fields[0].size()>1024||fields[1].empty()||fields[1].size()>1024||fields[2].empty())return std::nullopt;
    return std::make_pair(fields,p);
}
inline void extract(std::filesystem::path const& root,std::filesystem::path const& path){
    auto name=std::filesystem::relative(path,root).generic_wstring();scan::progress(name);
    std::ifstream in(path,std::ios::binary|std::ios::ate);if(!in)throw std::runtime_error("Config read failed");auto size=in.tellg();if(size<0)throw std::runtime_error("Invalid config size");std::vector<unsigned char>b(static_cast<size_t>(size));in.seekg(0);if(!b.empty())in.read(reinterpret_cast<char*>(b.data()),b.size());if(!in&&b.size())throw std::runtime_error("Config read failed");
    size_t count=0;std::set<size_t> seen;
    auto pass=[&](std::wstring const& data,size_t stride,size_t base,bool binary){
        size_t p=0;
        while((p=data.find(L"NSLOCTEXT",p))!=std::wstring::npos){
            auto at=p++;if(at&&((data[at-1]>=L'A'&&data[at-1]<=L'Z')||(data[at-1]>=L'a'&&data[at-1]<=L'z')||data[at-1]==L'_'))continue;
            if(!binary){auto line=data.rfind(L'\n',at);line=line==std::wstring::npos?0:line+1;while(line<at&&(data[line]==L' '||data[line]==L'\t'))++line;if(data[line]==L';'||data[line]==L'#'||data.substr(line,2)==L"//")continue;}
            auto parsed=parse(data,at,stride==1);if(!parsed)continue;size_t offset=base+at*stride;if(!seen.insert(offset).second)continue;
            auto const& f=parsed->first;texts.push_back(FText{f[0],f[1],f[2],name,offset,L"config_nsloctext"});++count;p=parsed->second;
        }
    };
    bool utf16=b.size()>1&&((b[0]==0xff&&b[1]==0xfe)||(b[0]==0xfe&&b[1]==0xff));
    bool binary=!utf16&&std::find(b.begin(),b.end(),0)!=b.end();
    if(!utf16){size_t bom=b.size()>=3&&b[0]==0xef&&b[1]==0xbb&&b[2]==0xbf?3:0;std::wstring text;text.reserve(b.size()-bom);for(size_t i=bom;i<b.size();++i)text+=b[i];pass(text,1,bom,binary);}
    if(utf16){bool big=b[0]==0xfe;std::wstring text;for(size_t i=2;i+1<b.size();i+=2)text+=static_cast<wchar_t>(big?(b[i]<<8|b[i+1]):(b[i]|b[i+1]<<8));pass(text,2,2,false);}
    else if(binary){for(size_t alignment=0;alignment<2;++alignment){std::wstring text;for(size_t i=alignment;i+1<b.size();i+=2)text+=static_cast<wchar_t>(b[i]|b[i+1]<<8);pass(text,2,alignment,true);}}
    files.push_back({name,count});
}
}
