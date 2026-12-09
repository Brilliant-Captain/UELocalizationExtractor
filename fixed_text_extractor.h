#pragma once
namespace fixed_scan {
struct Entry {
    std::wstring source,asset,storage,context,context_namespace,context_key;
    size_t offset=0,record_offset=0;
};
inline std::vector<Entry> entries;
inline constexpr std::string_view signature{"\x02\0\0\0\xFF\x01\0\0\0",9};
inline std::optional<std::pair<std::wstring,size_t>> read_string(std::vector<char> const& buffer,size_t at) {
    if(at>buffer.size()||buffer.size()-at<4)return std::nullopt;
    int32_t signed_length=0;memcpy(&signed_length,buffer.data()+at,4);
    int64_t length=signed_length;bool wide=length<0;if(wide)length=-length;
    if(length<2||length>65536)return std::nullopt;
    size_t bytes=static_cast<size_t>(length)*(wide?2:1),start=at+4;
    if(bytes>buffer.size()-start)return std::nullopt;
    std::wstring text;
    if(wide){
        if(buffer[start+bytes-1]||buffer[start+bytes-2])return std::nullopt;
        for(size_t i=0;i+2<bytes;i+=2){
            uint16_t ch=0;memcpy(&ch,buffer.data()+start+i,2);
            if(!ch||!good_ch(ch))return std::nullopt;
            if(ch>=0xD800&&ch<=0xDBFF){
                if(i+4>=bytes)return std::nullopt;
                uint16_t next=0;memcpy(&next,buffer.data()+start+i+2,2);
                if(next<0xDC00||next>0xDFFF)return std::nullopt;
                text.push_back(ch);text.push_back(next);i+=2;
            }else if(ch>=0xDC00&&ch<=0xDFFF)return std::nullopt;
            else text.push_back(ch);
        }
    }else{
        if(buffer[start+bytes-1])return std::nullopt;
        auto value=decode_utf8_text(buffer.data()+start,bytes-1);if(!value)return std::nullopt;text=std::move(*value);
    }
    if(text.empty()||all_white_spaces(text)||!has_letter(text))return std::nullopt;
    return std::pair{std::move(text),start+bytes};
}
inline void invariant(std::vector<char> const& buffer,size_t at,std::wstring const& asset){
    if(at>=buffer.size()||static_cast<unsigned char>(buffer[at])!=2||!test_signature(signature,buffer,at))return;
    if(auto value=read_string(buffer,at+signature.size()))
        entries.push_back({value->first,asset,L"Invariant FText",L"",L"",L"",at+signature.size(),at});
}
inline void adjacent(std::vector<char> const& buffer,size_t at,std::wstring const& asset,FText const& parent){
    if(auto value=read_string(buffer,at))
        entries.push_back({value->first,asset,L"Adjacent FString (review)",parent.s,parent.ns,parent.key,at,at});
}
inline bool all_strings=false;
inline size_t ordinary_records=0;
inline std::vector<std::wstring> limited_assets;
inline void ordinary(std::vector<char> const& buffer,std::wstring const& asset,std::vector<std::pair<size_t,size_t>> const& consumed) {
    if(!all_strings)return;
    size_t start=0;
    // Zen package names/imports in the header are not display string candidates.
    if(buffer.size()>=64){
        uint32_t tag=0,header=0;memcpy(&tag,buffer.data(),4);memcpy(&header,buffer.data()+4,4);
        if(tag==0&&header>=64&&header<=buffer.size())start=header;
    }
    std::map<size_t,size_t> reserved;
    for(auto const& span:consumed)reserved[span.first]=span.second;
    for(size_t n=entries.size();n>0;--n){
        auto const& e=entries[n-1];if(e.asset!=asset)break;
        if(auto v=read_string(buffer,e.offset))reserved[e.record_offset]=v->second;
    }
    size_t file_records=0;
    for(size_t at=start;at+4<=buffer.size();++at){
        if((at&65535)==0)scan::advance(at,buffer.size());
        auto it=reserved.upper_bound(at);
        if(it!=reserved.begin()){--it;if(at>=it->first&&at<it->second){at=it->second-1;continue;}}
        auto value=read_string(buffer,at);
        if(!value)continue;
        auto const& text=value->first;
        size_t letters=0;for(auto ch:text)if(u_isalpha(ch))++letters;
        bool technical=text.size()>=8192||letters<2||text.starts_with(L"/")||text.find(static_cast<wchar_t>(92))!=std::wstring::npos;
        for(auto marker:{L"/Game/",L"/Script/",L"Default__",L"http://",L"https://"})if(text.find(marker)!=std::wstring::npos)technical=true;
        if(text.find(L'_')!=std::wstring::npos&&text.find(L' ')==std::wstring::npos&&text.find(L"__")==std::wstring::npos)technical=true;
        if(technical){at=value->second-1;continue;}
        if(file_records>=20000||ordinary_records>=1000000){limited_assets.push_back(asset);break;}
        entries.push_back({value->first,asset,L"FString candidate (review)",L"",L"",L"",at,at});
        ++file_records;++ordinary_records;at=value->second-1;
    }
}

}

