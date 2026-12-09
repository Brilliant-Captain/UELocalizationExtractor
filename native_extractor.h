#pragma once
#include "third_party/capstone/include/capstone/capstone.h"
#include <cstring>
#include <unordered_map>

namespace native_scan {
inline bool enabled=false;
inline std::vector<std::filesystem::path> extra_files;
struct Candidate { FText text; uint64_t call_rva=0,target_rva=0,function_rva=0; bool accepted=false; };
struct FileResult { std::wstring path,status; size_t functions=0,accepted=0; std::vector<Candidate> candidates; };
inline std::vector<FileResult> results;
struct Section {uint32_t va,offset,size,flags;};
struct Function {uint32_t begin,end;};
class PeImage {
public:
    std::vector<uint8_t> bytes;
    std::vector<Section> sections;
    std::vector<Function> functions;
    uint64_t base=0;
    std::map<uint64_t,std::optional<std::wstring>> strings;
    template<class T>T read(size_t offset) const {if(offset>bytes.size()||sizeof(T)>bytes.size()-offset)throw std::runtime_error("Truncated PE data");T v;std::memcpy(&v,bytes.data()+offset,sizeof(v));return v;}
    std::optional<size_t> offset(uint64_t rva,size_t count=1)const{
        for(auto const& s:sections)if(rva>=s.va&&rva-s.va<=s.size&&count<=s.size-(rva-s.va))return static_cast<size_t>(s.offset+rva-s.va);
        return std::nullopt;
    }
    bool executable(uint64_t rva)const{for(auto const& s:sections)if(rva>=s.va&&rva-s.va<s.size)return (s.flags&IMAGE_SCN_MEM_EXECUTE)!=0;return false;}
    explicit PeImage(std::filesystem::path const& path){
        std::ifstream in(path,std::ios::binary|std::ios::ate);if(!in)throw std::runtime_error("PE read failed");auto size=in.tellg();if(size<64)throw std::runtime_error("Not a complete PE image");
        bytes.resize(static_cast<size_t>(size));in.seekg(0);in.read(reinterpret_cast<char*>(bytes.data()),bytes.size());if(!in)throw std::runtime_error("PE read failed");
        auto dos=read<IMAGE_DOS_HEADER>(0);if(dos.e_magic!=IMAGE_DOS_SIGNATURE||dos.e_lfanew<0)throw std::runtime_error("Not a PE image");
        size_t pe=dos.e_lfanew;if(read<uint32_t>(pe)!=IMAGE_NT_SIGNATURE)throw std::runtime_error("Invalid PE signature");
        auto file=read<IMAGE_FILE_HEADER>(pe+4);if(file.Machine!=IMAGE_FILE_MACHINE_AMD64)throw std::runtime_error("Only Windows x64 PE is supported");
        if(file.SizeOfOptionalHeader<sizeof(IMAGE_OPTIONAL_HEADER64))throw std::runtime_error("Incomplete PE64 header");
        auto opt=read<IMAGE_OPTIONAL_HEADER64>(pe+4+sizeof(file));if(opt.Magic!=IMAGE_NT_OPTIONAL_HDR64_MAGIC)throw std::runtime_error("Not a PE64 image");base=opt.ImageBase;
        if(opt.DataDirectory[IMAGE_DIRECTORY_ENTRY_COM_DESCRIPTOR].VirtualAddress)throw std::runtime_error("Managed .NET image is outside native UE scanning");
        size_t header=pe+4+sizeof(file)+file.SizeOfOptionalHeader;
        for(unsigned i=0;i<file.NumberOfSections;++i){auto s=read<IMAGE_SECTION_HEADER>(header+i*sizeof(IMAGE_SECTION_HEADER));if(s.PointerToRawData>bytes.size()||s.SizeOfRawData>bytes.size()-s.PointerToRawData)throw std::runtime_error("Invalid PE section range");sections.push_back({s.VirtualAddress,s.PointerToRawData,s.SizeOfRawData,s.Characteristics});}
        auto pdata=opt.DataDirectory[IMAGE_DIRECTORY_ENTRY_EXCEPTION];auto po=offset(pdata.VirtualAddress,pdata.Size);
        if(!po||pdata.Size<12)throw std::runtime_error("No x64 function boundary table (.pdata)");
        for(size_t i=0;i+12<=pdata.Size;i+=12){auto begin=read<uint32_t>(*po+i),end=read<uint32_t>(*po+i+4);if(end>begin&&executable(begin)&&offset(begin,end-begin))functions.push_back({begin,end});}
        std::sort(functions.begin(),functions.end(),[](auto const& a,auto const& b){return a.begin<b.begin;});
    }
    std::optional<std::wstring> wide(uint64_t rva){
        if(auto found=strings.find(rva);found!=strings.end())return found->second;
        std::optional<std::wstring> value;
        for(auto const& s:sections){
            if((s.flags&IMAGE_SCN_MEM_EXECUTE)||(s.flags&IMAGE_SCN_MEM_WRITE)||rva<s.va||rva-s.va>=s.size||(rva&1))continue;
            size_t at=s.offset+static_cast<size_t>(rva-s.va),end=s.offset+s.size;std::wstring text;
            for(size_t i=at;i+1<end&&text.size()<=8192;i+=2){
                auto c=read<uint16_t>(i);
                if(!c){if(text.empty()||WideCharToMultiByte(CP_UTF8,WC_ERR_INVALID_CHARS,text.data(),static_cast<int>(text.size()),nullptr,0,nullptr,nullptr)>0)value=std::move(text);break;}
                if(!good_ch(c))break;text.push_back(c);
            }
            break;
        }
        strings.emplace(rva,value);return value;
    }
};
class Decoder {
    HMODULE library=nullptr;
public:
    decltype(&cs_open) open=nullptr;decltype(&cs_option) option=nullptr;decltype(&cs_close) close=nullptr;
    decltype(&cs_malloc) alloc=nullptr;decltype(&cs_free) free_ins=nullptr;decltype(&cs_disasm_iter) next=nullptr;decltype(&cs_regs_access) access=nullptr;
    csh handle=0;cs_insn* instruction=nullptr;
    Decoder(){
        wchar_t path[32768];auto n=GetModuleFileNameW(nullptr,path,32768);if(!n||n==32768)throw std::runtime_error("Engine path unavailable");
        auto dll=std::filesystem::path(path).parent_path()/L"capstone.dll";library=LoadLibraryW(dll.c_str());if(!library)throw std::runtime_error("Native decoder dependency capstone.dll is missing");
        open=reinterpret_cast<decltype(open)>(GetProcAddress(library,"cs_open"));option=reinterpret_cast<decltype(option)>(GetProcAddress(library,"cs_option"));close=reinterpret_cast<decltype(close)>(GetProcAddress(library,"cs_close"));
        alloc=reinterpret_cast<decltype(alloc)>(GetProcAddress(library,"cs_malloc"));free_ins=reinterpret_cast<decltype(free_ins)>(GetProcAddress(library,"cs_free"));next=reinterpret_cast<decltype(next)>(GetProcAddress(library,"cs_disasm_iter"));access=reinterpret_cast<decltype(access)>(GetProcAddress(library,"cs_regs_access"));
        if(!open||!option||!close||!alloc||!free_ins||!next||!access)throw std::runtime_error("Incomplete Capstone API");
        if(open(CS_ARCH_X86,CS_MODE_64,&handle)!=CS_ERR_OK)throw std::runtime_error("Native decoder initialization failed");
        option(handle,CS_OPT_DETAIL,CS_OPT_ON);instruction=alloc(handle);if(!instruction)throw std::runtime_error("Native decoder allocation failed");
    }
    ~Decoder(){if(instruction)free_ins(instruction,1);if(handle)close(&handle);if(library)FreeLibrary(library);}
};
inline unsigned reg_root(unsigned reg){
    switch(reg){
    case X86_REG_EAX:case X86_REG_AX:case X86_REG_AL:case X86_REG_AH:return X86_REG_RAX;
    case X86_REG_EBX:case X86_REG_BX:case X86_REG_BL:case X86_REG_BH:return X86_REG_RBX;
    case X86_REG_ECX:case X86_REG_CX:case X86_REG_CL:case X86_REG_CH:return X86_REG_RCX;
    case X86_REG_EDX:case X86_REG_DX:case X86_REG_DL:case X86_REG_DH:return X86_REG_RDX;
    case X86_REG_ESI:case X86_REG_SI:case X86_REG_SIL:return X86_REG_RSI;
    case X86_REG_EDI:case X86_REG_DI:case X86_REG_DIL:return X86_REG_RDI;
    case X86_REG_ESP:case X86_REG_SP:case X86_REG_SPL:return X86_REG_RSP;
    case X86_REG_EBP:case X86_REG_BP:case X86_REG_BPL:return X86_REG_RBP;
    case X86_REG_R8D:case X86_REG_R8W:case X86_REG_R8B:return X86_REG_R8;
    case X86_REG_R9D:case X86_REG_R9W:case X86_REG_R9B:return X86_REG_R9;
    case X86_REG_R10D:case X86_REG_R10W:case X86_REG_R10B:return X86_REG_R10;
    case X86_REG_R11D:case X86_REG_R11W:case X86_REG_R11B:return X86_REG_R11;
    case X86_REG_R12D:case X86_REG_R12W:case X86_REG_R12B:return X86_REG_R12;
    case X86_REG_R13D:case X86_REG_R13W:case X86_REG_R13B:return X86_REG_R13;
    case X86_REG_R14D:case X86_REG_R14W:case X86_REG_R14B:return X86_REG_R14;
    case X86_REG_R15D:case X86_REG_R15W:case X86_REG_R15B:return X86_REG_R15;
    default:return reg;
    }
}
struct Value {enum Kind {Unknown,String,Stack} kind=Unknown;std::wstring text;unsigned base=0;int64_t displacement=0;};
using StackKey=std::pair<unsigned,int64_t>;
struct Constructed {std::wstring text;uint64_t target;size_t step;};
inline bool namespace_ok(std::wstring const& ns){
    if(ns.size()>128)return false;
    return std::all_of(ns.begin(),ns.end(),[](wchar_t c){return (c>=L'a'&&c<=L'z')||(c>=L'A'&&c<=L'Z')||(c>=L'0'&&c<=L'9')||std::wstring_view(L"_./:-[]").find(c)!=std::wstring_view::npos;});
}
inline void analyze_function(PeImage& pe,Decoder& decoder,Function const& function,FileResult& result){
    auto offset=pe.offset(function.begin,function.end-function.begin);if(!offset)return;
    const uint8_t* code=pe.bytes.data()+*offset;size_t remaining=function.end-function.begin;uint64_t address=pe.base+function.begin;
    std::map<unsigned,Value> regs;std::map<StackKey,Constructed> stack;size_t step=0;
    while(remaining&&decoder.next(decoder.handle,&code,&remaining,&address,decoder.instruction)){
        auto const& ins=*decoder.instruction;auto const& x=ins.detail->x86;++step;
        bool branch=false,ret=false;
        for(unsigned i=0;i<ins.detail->groups_count;++i){branch|=ins.detail->groups[i]==CS_GRP_JUMP;ret|=ins.detail->groups[i]==CS_GRP_RET;}
        if(branch||ret){regs.clear();stack.clear();continue;}
        if(ins.id==X86_INS_CALL){
            uint64_t target=0;if(x.op_count&&x.operands[0].type==X86_OP_IMM&&static_cast<uint64_t>(x.operands[0].imm)>=pe.base)target=x.operands[0].imm-pe.base;
            bool valid_target=target&&pe.executable(target);
            auto a=regs[X86_REG_RDX],b=regs[X86_REG_R8],c=regs[X86_REG_R9],out=regs[X86_REG_RCX];
            std::wstring ns,key,source,method;
            if(valid_target&&a.kind==Value::String&&b.kind==Value::String&&c.kind==Value::String){source=a.text;ns=b.text;key=c.text;method=L"native_x64_direct";}
            if(valid_target&&a.kind==Value::Stack&&b.kind==Value::Stack&&c.kind==Value::String){
                auto na=stack.find({a.base,a.displacement}),kb=stack.find({b.base,b.displacement});
                if(na!=stack.end()&&kb!=stack.end()&&na->second.target==kb->second.target&&na->second.target!=target&&step-na->second.step<=96&&step-kb->second.step<=96){
                    ns=na->second.text;key=kb->second.text;source=c.text;method=L"native_x64_textkey";
                }
            }
            if(!method.empty()&&namespace_ok(ns)&&!key.empty()&&key.size()<=256&&!source.empty()&&!all_white_spaces(source)){
                auto rva=ins.address-pe.base;auto raw=pe.offset(rva,ins.size);
                if(raw){FText text{ns,key,source,result.path,*raw,method};text.call_rva=rva;text.target_rva=target;result.candidates.push_back({std::move(text),rva,target,function.begin,false});}
            }
            if(valid_target&&out.kind==Value::Stack&&a.kind==Value::String)stack[{out.base,out.displacement}]={a.text,target,step};
            for(auto reg:{X86_REG_RAX,X86_REG_RCX,X86_REG_RDX,X86_REG_R8,X86_REG_R9,X86_REG_R10,X86_REG_R11})regs.erase(reg);
            continue;
        }
        std::optional<std::pair<unsigned,Value>> assign;
        if(x.op_count>=2&&x.operands[0].type==X86_OP_REG&&x.operands[0].size==8){
            unsigned dest=reg_root(x.operands[0].reg);auto const& src=x.operands[1];Value value;
            if(ins.id==X86_INS_LEA&&src.type==X86_OP_MEM&&src.mem.index==X86_REG_INVALID){
                if(src.mem.base==X86_REG_RIP){auto rva=ins.address-pe.base+ins.size+src.mem.disp;if(auto text=pe.wide(rva))value={Value::String,*text};}
                else if(src.mem.base==X86_REG_RSP||src.mem.base==X86_REG_RBP)value={Value::Stack,L"",static_cast<unsigned>(src.mem.base),src.mem.disp};
            }else if(ins.id==X86_INS_MOV&&src.type==X86_OP_REG)value=regs[reg_root(src.reg)];
            assign=std::make_pair(dest,value);
        }
        for(unsigned i=0;i<x.op_count;++i){auto const& op=x.operands[i];if(op.type==X86_OP_MEM&&(op.access&CS_AC_WRITE)&&(op.mem.base==X86_REG_RSP||op.mem.base==X86_REG_RBP)){
            for(auto it=stack.begin();it!=stack.end();){if(it->first.first==op.mem.base&&it->first.second>=op.mem.disp&&it->first.second<op.mem.disp+op.size)it=stack.erase(it);else++it;}
        }}
        cs_regs reads,writes;uint8_t read_count=0,write_count=0;
        if(decoder.access(decoder.handle,&ins,reads,&read_count,writes,&write_count)==CS_ERR_OK)for(unsigned i=0;i<write_count;++i){auto reg=reg_root(writes[i]);regs.erase(reg);if(reg==X86_REG_RSP||reg==X86_REG_RBP)stack.clear();}
        if(assign)regs[assign->first]=std::move(assign->second);
    }
}
#include "native_paths.h"
inline void extract(std::filesystem::path const& path){
    FileResult result;result.path=std::filesystem::absolute(path).wstring();scan::progress(result.path);
    try{
        PeImage pe(path);Decoder decoder;std::set<size_t> selected;
        for(auto const& section:pe.sections)if(section.flags&IMAGE_SCN_MEM_EXECUTE){
            for(size_t i=0;i+7<=section.size;++i){
                if((i&0x3ffff)==0)scan::advance(section.offset+i,pe.bytes.size());
                auto off=section.offset+i;
                if((pe.bytes[off]!=0x48&&pe.bytes[off]!=0x4c)||pe.bytes[off+1]!=0x8d||(pe.bytes[off+2]&0xc7)!=0x05)continue;
                auto rva=static_cast<uint64_t>(section.va)+i;auto target=rva+7+pe.read<int32_t>(off+3);auto value=pe.wide(target);
                if(!value||value->empty()||value->size()>128||!namespace_ok(*value))continue;
                auto found=std::upper_bound(pe.functions.begin(),pe.functions.end(),rva,[](uint64_t value,Function const& f){return value<f.begin;});
                if(found!=pe.functions.begin()){--found;if(rva<found->end)selected.insert(found-pe.functions.begin());}
            }
        }
        size_t done=0;for(auto index:selected){analyze_function(pe,decoder,pe.functions[index],result);++result.functions;if((++done%128)==0)scan::emit_progress("native_analysis");}
        std::map<std::pair<uint64_t,std::wstring>,std::set<std::pair<std::wstring,std::wstring>>> support;
        for(auto const& c:result.candidates)support[{c.target_rva,c.text.method}].insert({c.text.ns,c.text.key});
        for(auto& c:result.candidates)if(c.text.method==L"native_x64_textkey"&&support[{c.target_rva,c.text.method}].size()>=2){c.accepted=true;++result.accepted;}
        std::set<uint64_t> known_targets;
        for(auto const& c:result.candidates)if(c.accepted)known_targets.insert(c.target_rva);
        if(!known_targets.empty())for(auto index:selected){
            auto const& f=pe.functions[index];auto off=pe.offset(f.begin,f.end-f.begin);if(!off)continue;bool call=false;
            for(size_t n=0;n+5<=f.end-f.begin;++n)if(pe.bytes[*off+n]==0xe8){auto target=static_cast<uint64_t>(f.begin)+n+5+pe.read<int32_t>(*off+n+1);if(known_targets.contains(target)){call=true;break;}}
            if(call)analyze_paths(pe,decoder,f,result,known_targets);
        }
        result.accepted=std::count_if(result.candidates.begin(),result.candidates.end(),[](auto const& c){return c.accepted;});
        result.status=result.accepted?L"matched":result.candidates.empty()?L"no_supported_call_patterns":L"candidates_need_review";
    }catch(std::exception const& e){std::string s=e.what();result.status=L"skipped: "+std::wstring(s.begin(),s.end());}
    results.push_back(std::move(result));
}
}
