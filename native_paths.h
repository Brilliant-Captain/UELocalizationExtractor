#pragma once
// Included inside native_scan after the straight-line recognizer.
struct FlowInstruction {
    uint64_t rva=0;unsigned id=0;uint16_t size=0;cs_x86 x{};std::vector<unsigned> writes;bool branch=false,ret=false;
};
struct FlowState {
    size_t pc=0,steps=0;std::map<unsigned,Value> regs;std::map<StackKey,Constructed> stack;
    std::map<unsigned,uint64_t> symbols;std::map<std::pair<uint64_t,unsigned>,bool> assumptions;
    std::pair<uint64_t,unsigned> flag{};bool flag_valid=false;std::set<size_t> visited;
};
inline void analyze_paths(PeImage& pe,Decoder& decoder,Function const& function,FileResult& result,std::set<uint64_t> const& allowed){
    auto offset=pe.offset(function.begin,function.end-function.begin);if(!offset)return;
    const uint8_t* code=pe.bytes.data()+*offset;size_t remaining=function.end-function.begin;uint64_t address=pe.base+function.begin;
    std::vector<FlowInstruction> instructions;std::map<uint64_t,size_t> index;
    while(remaining&&decoder.next(decoder.handle,&code,&remaining,&address,decoder.instruction)){
        auto const& ins=*decoder.instruction;FlowInstruction item;item.rva=ins.address-pe.base;item.id=ins.id;item.size=ins.size;item.x=ins.detail->x86;
        for(unsigned i=0;i<ins.detail->groups_count;++i){item.branch|=ins.detail->groups[i]==CS_GRP_JUMP;item.ret|=ins.detail->groups[i]==CS_GRP_RET;}
        cs_regs reads,writes;uint8_t nr=0,nw=0;if(decoder.access(decoder.handle,&ins,reads,&nr,writes,&nw)==CS_ERR_OK)for(unsigned i=0;i<nw;++i)item.writes.push_back(reg_root(writes[i]));
        index[item.rva]=instructions.size();instructions.push_back(std::move(item));
    }
    auto target_of=[&](FlowInstruction const& i)->std::optional<size_t>{if(i.x.op_count&&i.x.operands[0].type==X86_OP_IMM){auto t=static_cast<uint64_t>(i.x.operands[0].imm)-pe.base;auto it=index.find(t);if(it!=index.end())return it->second;}return std::nullopt;};
    std::set<size_t> seeds{0};bool needed=false;
    for(size_t n=0;n<instructions.size();++n){auto const& i=instructions[n];if(i.id==X86_INS_CALL&&i.x.op_count&&i.x.operands[0].type==X86_OP_IMM&&allowed.contains(static_cast<uint64_t>(i.x.operands[0].imm)-pe.base))needed=true;
        if(i.branch){if(auto target=target_of(i))seeds.insert(*target);if(n+1<instructions.size())seeds.insert(n+1);}}
    if(!needed)return;
    size_t total_steps=0,total_states=0;std::set<std::tuple<uint64_t,std::wstring,std::wstring,std::wstring>> existing;
    for(auto const& c:result.candidates)if(c.function_rva==function.begin)existing.emplace(c.call_rva,c.text.ns,c.text.key,c.text.s);
    for(auto seed:seeds){
        if(total_steps>=24000||total_states>=2048)break;
        std::vector<FlowState> work(1);work.back().pc=seed;size_t seed_states=0,seed_steps=0;
        while(!work.empty()&&total_steps<24000&&total_states<2048&&seed_states<16&&seed_steps<1500){
            auto state=std::move(work.back());work.pop_back();++total_states;++seed_states;
            while(state.pc<instructions.size()&&state.steps<768&&++total_steps<24000&&++seed_steps<1500){
                size_t pc=state.pc;auto const& ins=instructions[pc];auto const& x=ins.x;
                if(!state.visited.insert(pc).second)break;++state.steps;++state.pc;if(ins.ret)break;
                auto symbol=[&](unsigned reg){reg=reg_root(reg);auto it=state.symbols.find(reg);return it==state.symbols.end()?(static_cast<uint64_t>(function.begin)<<16)|reg:it->second;};
                auto choose=[&](bool equal,size_t true_pc,size_t false_pc,auto on_true,auto on_false){
                    auto condition=state.flag_valid?state.flag:std::make_pair((ins.rva<<16)|0xffff,0u);
                    auto it=state.assumptions.find(condition);
                    if(it!=state.assumptions.end()){if(it->second==equal){on_true(state);state.pc=true_pc;}else{on_false(state);state.pc=false_pc;}return;}
                    auto other=state;other.assumptions[condition]=!equal;on_false(other);other.pc=false_pc;
                    if(work.size()<64)work.push_back(std::move(other));
                    state.assumptions[condition]=equal;on_true(state);state.pc=true_pc;
                };
                if(ins.branch){
                    auto dest=target_of(ins);if(ins.id==X86_INS_JMP){if(!dest)break;state.pc=*dest;continue;}
                    if(!dest)break;
                    if(ins.id==X86_INS_JE||ins.id==X86_INS_JNE)choose(ins.id==X86_INS_JE,*dest,pc+1,[](auto&){},[](auto&){});
                    else {auto other=state;other.pc=*dest;other.regs.clear();other.stack.clear();other.assumptions.clear();other.flag_valid=false;if(work.size()<64)work.push_back(std::move(other));state.regs.clear();state.stack.clear();state.assumptions.clear();state.flag_valid=false;}
                    continue;
                }
                if((ins.id==X86_INS_CMOVE||ins.id==X86_INS_CMOVNE)&&x.op_count==2&&x.operands[0].type==X86_OP_REG&&x.operands[1].type==X86_OP_REG){
                    unsigned dst=reg_root(x.operands[0].reg),src=reg_root(x.operands[1].reg);auto value=state.regs[src];auto sym=symbol(src);
                    choose(ins.id==X86_INS_CMOVE,pc+1,pc+1,[&](auto& s){s.regs[dst]=value;s.symbols[dst]=sym;},[](auto&){});continue;
                }
                if(ins.id==X86_INS_CALL){
                    uint64_t target=x.op_count&&x.operands[0].type==X86_OP_IMM?static_cast<uint64_t>(x.operands[0].imm)-pe.base:0;
                    auto a=state.regs[X86_REG_RDX],b=state.regs[X86_REG_R8],c=state.regs[X86_REG_R9],output=state.regs[X86_REG_RCX];
                    if(allowed.contains(target)&&a.kind==Value::Stack&&b.kind==Value::Stack&&c.kind==Value::String){
                        auto ns=state.stack.find({a.base,a.displacement}),key=state.stack.find({b.base,b.displacement});
                        if(ns!=state.stack.end()&&key!=state.stack.end()&&ns->second.target==key->second.target&&ns->second.target!=target&&state.steps-ns->second.step<=128&&state.steps-key->second.step<=128&&namespace_ok(ns->second.text)&&!key->second.text.empty()&&key->second.text.size()<=256&&!c.text.empty()&&!all_white_spaces(c.text)){
                            auto identity=std::make_tuple(ins.rva,ns->second.text,key->second.text,c.text);
                            if(existing.insert(identity).second){auto raw=pe.offset(ins.rva,ins.size);if(raw){FText text{ns->second.text,key->second.text,c.text,result.path,*raw,L"native_x64_textkey_flow"};text.call_rva=ins.rva;text.target_rva=target;result.candidates.push_back({std::move(text),ins.rva,target,function.begin,true});}}
                        }
                    }
                    if(target&&pe.executable(target)&&output.kind==Value::Stack&&a.kind==Value::String)state.stack[{output.base,output.displacement}]={a.text,target,state.steps};
                    for(auto reg:{X86_REG_RAX,X86_REG_RCX,X86_REG_RDX,X86_REG_R8,X86_REG_R9,X86_REG_R10,X86_REG_R11}){state.regs.erase(reg);state.symbols[reg]=(ins.rva<<16)|reg;}
                    state.flag_valid=false;
                    if(allowed.contains(target))break;
                    continue;
                }
                bool test=x.op_count==2&&((ins.id==X86_INS_TEST&&x.operands[0].type==X86_OP_REG&&x.operands[1].type==X86_OP_REG&&x.operands[0].reg==x.operands[1].reg)||(ins.id==X86_INS_CMP&&x.operands[0].type==X86_OP_REG&&x.operands[1].type==X86_OP_IMM&&x.operands[1].imm==0));
                if(test){state.flag={symbol(x.operands[0].reg),x.operands[0].size};state.flag_valid=true;continue;}
                if(x.eflags&(X86_EFLAGS_MODIFY_ZF|X86_EFLAGS_RESET_ZF|X86_EFLAGS_SET_ZF|X86_EFLAGS_UNDEFINED_ZF))state.flag_valid=false;
                std::optional<std::pair<unsigned,Value>> assign;std::optional<std::pair<unsigned,uint64_t>> alias;
                if(x.op_count>=2&&x.operands[0].type==X86_OP_REG){
                    unsigned dst=reg_root(x.operands[0].reg);auto const& src=x.operands[1];
                    if((ins.id==X86_INS_MOV||ins.id==X86_INS_MOVZX)&&src.type==X86_OP_REG){alias={{dst,symbol(src.reg)}};if(x.operands[0].size==8&&src.size==8)assign={{dst,state.regs[reg_root(src.reg)]}};}
                    if(ins.id==X86_INS_LEA&&x.operands[0].size==8&&src.type==X86_OP_MEM&&src.mem.index==X86_REG_INVALID){Value value;
                        if(src.mem.base==X86_REG_RIP){if(auto text=pe.wide(ins.rva+ins.size+src.mem.disp))value={Value::String,*text};}
                        else if(src.mem.base==X86_REG_RSP||src.mem.base==X86_REG_RBP)value={Value::Stack,L"",static_cast<unsigned>(src.mem.base),src.mem.disp};
                        else if(auto from=state.regs[reg_root(src.mem.base)];from.kind==Value::Stack)value={Value::Stack,L"",from.base,from.displacement+src.mem.disp};
                        assign={{dst,value}};
                    }
                }
                for(unsigned n=0;n<x.op_count;++n){auto const& op=x.operands[n];if(op.type==X86_OP_MEM&&(op.access&CS_AC_WRITE)&&(op.mem.base==X86_REG_RSP||op.mem.base==X86_REG_RBP))for(auto it=state.stack.begin();it!=state.stack.end();){if(it->first.first==op.mem.base&&it->first.second>=op.mem.disp&&it->first.second<op.mem.disp+op.size)it=state.stack.erase(it);else++it;}}
                for(auto reg:ins.writes){state.regs.erase(reg);state.symbols[reg]=(ins.rva<<16)|reg;if(reg==X86_REG_RSP||reg==X86_REG_RBP)state.stack.clear();}
                if(assign)state.regs[assign->first]=assign->second;if(alias)state.symbols[alias->first]=alias->second;
            }
        }
    }
}
