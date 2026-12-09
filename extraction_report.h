#pragma once
namespace scan {
using Identity = std::pair<std::wstring, std::wstring>;
using Variants = std::map<std::wstring, std::vector<FText const*>>;
using Groups = std::map<Identity, Variants>;
struct ConflictFile {
    std::filesystem::path path;
    size_t entries;
};
inline std::string hex_hash(uint32_t hash) {
    std::ostringstream s; s << std::hex << std::uppercase << std::setw(8) << std::setfill('0') << hash; return s.str();
}
inline void append_entry(locres_vector& entries, Identity const& id, std::wstring const& source, std::wstring const& origin) {
    if (entries.empty() || entries.back().first != id.first)
        entries.emplace_back(id.first, std::vector<FEntry>{});
    entries.back().second.push_back(FEntry{id.second,crc32::StrCrc32(source),source,origin});
}
inline std::filesystem::path conflict_path(std::filesystem::path const& output, size_t index) {
    auto name = output.stem().wstring() + L".conflicts";
    if (index) name += L"." + std::to_wstring(index + 1);
    return output.parent_path() / (name + L".locres");
}
inline std::filesystem::path native_all_path(std::filesystem::path const& output,size_t index){
    auto name=output.stem().wstring()+L".native-all";
    if(index)name+=L"."+std::to_wstring(index+1);
    return output.parent_path()/(name+L".locres");
}
inline void write_conflict_files(std::ostream& out, std::vector<ConflictFile> const& files) {
    out << '[';
    for (size_t i=0; i<files.size(); ++i) {
        if (i) out << ',';
        out << "{\"path\":" << json(std::filesystem::absolute(files[i].path).wstring())
            << ",\"entries\":" << files[i].entries << ",\"candidate_index\":" << i+1 << '}';
    }
    out << ']';
}
inline void write_group(std::ostream& out, Identity const& id, Variants const& variants,
                        std::vector<ConflictFile> const* files = nullptr) {
    out << "{\"namespace\":" << json(id.first) << ",\"key\":" << json(id.second) << ",\"variants\":[";
    size_t candidate = 0;
    for (auto const& [source, origins] : variants) {
        if (candidate) out << ',';
        out << "{\"source\":" << json(source) << ",\"source_hash\":\"" << hex_hash(crc32::StrCrc32(source)) << '"';
        if (files) out << ",\"candidate_file\":" << json(std::filesystem::absolute(files->at(candidate).path).wstring());
        ++candidate;
        out << ",\"origins\":[";
        bool first_origin = true;
        for (auto const* t : origins) {
            if (!first_origin) out << ','; first_origin = false;
            out << "{\"asset\":" << json(t->src) << ",\"offset\":" << t->offset << ",\"method\":" << json(t->method);
            if(t->call_rva)out<<",\"call_rva\":"<<t->call_rva<<",\"target_rva\":"<<t->target_rva;
            out<<'}';
        }
        out << "]}";
    }
    out << "]}";
}
#include "comparison_output.h"
inline int extract(std::filesystem::path const& input, std::filesystem::path const& output,
                   std::vector<std::string> const& signatures, bool all_uexps, bool old, bool with_source, bool strict, std::optional<std::filesystem::path> const& baseline = std::nullopt) {
    auto ext = extension(output);
    if (ext != L".locres" && ext != L".txt") throw std::runtime_error("Output must end in .locres or .txt");
    std::optional<ReferenceTable> reference;
    if(baseline){reference=read_reference(*baseline);protect_reference(*reference,output);}
    fixed_scan::entries.clear();fixed_scan::ordinary_records=0;fixed_scan::limited_assets.clear();
    std::vector<FText> texts;
    directory_extract(input, input, signatures, all_uexps, texts);
    emit_progress("checking",true);
    std::sort(texts.begin(), texts.end(), [](auto const& a, auto const& b) {
        return std::tie(a.ns,a.key,a.s,a.src,a.offset,a.method) < std::tie(b.ns,b.key,b.s,b.src,b.offset,b.method);
    });
    Groups groups;
    for (auto const& t : texts) groups[{t.ns,t.key}][t.s].push_back(&t);
    std::optional<ComparisonResult> comparison;
    if(reference)comparison=compare_reference(*reference,groups);
    size_t conflicts=0, variants_count=0, ready=0, conflict_entries=0;
    locres_vector entries;
    std::vector<locres_vector> candidate_tables;
    for (auto const& [id, variants] : groups) {
        variants_count += variants.size();
        if (variants.size() > 1) {
            ++conflicts;
            conflict_entries += variants.size();
            if (candidate_tables.size() < variants.size()) candidate_tables.resize(variants.size());
            size_t candidate=0;
            for (auto const& [source, origins] : variants)
                append_entry(candidate_tables[candidate++],id,source,origins.front()->src);
            continue;
        }
        ++ready;
        auto const& [source, origins] = *variants.begin();
        append_entry(entries,id,source,origins.front()->src);
    }
    Groups native_groups;
    for(auto const& file:native_scan::results)for(auto const& c:file.candidates)native_groups[{c.text.ns,c.text.key}][c.text.s].push_back(&c.text);
    std::vector<locres_vector> native_tables;
    size_t native_variants=0,native_conflicts=0,native_pending=0;
    for(auto const& f:native_scan::results)for(auto const& c:f.candidates)if(!c.accepted)++native_pending;
    for(auto const& [id,variants]:native_groups){
        native_variants+=variants.size();if(variants.size()>1)++native_conflicts;
        if(native_tables.size()<variants.size())native_tables.resize(variants.size());
        size_t i=0;for(auto const& [source,origins]:variants)append_entry(native_tables[i++],id,source,origins.front()->src);
    }
    Groups config_groups;
    for(auto const& t:config_scan::texts)config_groups[{t.ns,t.key}][t.s].push_back(&t);
    std::vector<locres_vector> config_tables;size_t config_variants=0,config_conflicts=0;
    for(auto const& [id,variants]:config_groups){
        config_variants+=variants.size();if(variants.size()>1)++config_conflicts;
        if(config_tables.size()<variants.size())config_tables.resize(variants.size());
        size_t i=0;for(auto const& [source,origins]:variants)append_entry(config_tables[i++],id,source,origins.front()->src);
    }
    auto config_path=[&](size_t i){return output.parent_path()/(output.stem().wstring()+L".config"+(i?L"."+std::to_wstring(i+1):L"")+L".locres");};
    bool blocked = strict && conflicts > 0;
    bool written = !blocked && ready > 0;
    bool native_only=!blocked&&!conflicts&&!ready&&!native_tables.empty();
    std::string status = blocked ? "blocked_by_conflicts" : conflicts ? "completed_with_conflicts" : ready ? "completed" : native_only ? "native_exported" : !config_tables.empty() ? "config_exported" : !fixed_scan::entries.empty() ? "fixed_text_exported" : "no_text";
    auto report = output; report += L".report.json";
    std::vector<ConflictFile> conflict_files,native_files,config_files;
    if(reference){
        protect_reference(*reference,report);
        for(size_t i=0;i<config_tables.size();++i)protect_reference(*reference,config_path(i));
        for(size_t i=0;i<candidate_tables.size();++i)protect_reference(*reference,conflict_path(output,i));
        for(size_t i=0;i<native_tables.size();++i)protect_reference(*reference,native_all_path(output,i));
        for(auto const& suffix:{L".comparison.csv",L".added.locres",L".changed.locres",L".native-candidates.csv"})protect_reference(*reference,comparison_path(output,suffix));
    }
    std::sort(fixed_scan::entries.begin(),fixed_scan::entries.end(),[](auto const& a,auto const& b){return std::tie(a.asset,a.offset,a.storage,a.source)<std::tie(b.asset,b.offset,b.storage,b.source);});
    fixed_scan::entries.erase(std::unique(fixed_scan::entries.begin(),fixed_scan::entries.end(),[](auto const& a,auto const& b){return a.asset==b.asset&&a.offset==b.offset&&a.storage==b.storage&&a.source==b.source;}),fixed_scan::entries.end());
    std::optional<std::filesystem::path> fixed_csv;
    size_t invariant_records=0,adjacent_records=0;
    if(!fixed_scan::entries.empty()){
        fixed_csv=output.parent_path()/(output.stem().wstring()+L".fixed-text.csv");
        if(reference)protect_reference(*reference,*fixed_csv);
        for(auto const& row:fixed_scan::entries)if(row.storage==L"Invariant FText")++invariant_records;else if(row.storage==L"Adjacent FString (review)")++adjacent_records;
    }
    emit_progress("writing",true);
    if(fixed_csv)atomic_write(*fixed_csv,[&](auto const& temp){
        std::ofstream out(temp,std::ios::binary);out.exceptions(std::ios::failbit|std::ios::badbit);
        out<<"\xEF\xBB\xBF"<<"asset,offset,record_offset,storage,source,translation,source_crc,context,context_namespace,context_key,review_required\r\n";
        for(auto const& row:fixed_scan::entries)out<<csv_field(row.asset)<<','<<row.offset<<','<<row.record_offset<<','<<csv_field(row.storage)<<','<<csv_field(row.source)<<",,"<<hex_hash(crc32::StrCrc32(row.source))<<','<<csv_field(row.context)<<','<<csv_field(row.context_namespace)<<','<<csv_field(row.context_key)<<",true\r\n";
        out.close();
    });
    for (size_t i=0; i<candidate_tables.size(); ++i) {
        auto path = conflict_path(output,i);
        size_t count=0;
        for (auto const& ns : candidate_tables[i]) count += ns.second.size();
        atomic_write(path,[&](auto const& temp) { write_to_locres_file(old,candidate_tables[i],temp); });
        conflict_files.push_back({path,count});
    }
    for(size_t i=0;i<native_tables.size();++i){
        auto file=native_all_path(output,i);size_t count=0;for(auto const& ns:native_tables[i])count+=ns.second.size();
        atomic_write(file,[&](auto const& temp){write_to_locres_file(old,native_tables[i],temp);});native_files.push_back({file,count});
    }
    for(size_t i=0;i<config_tables.size();++i){
        auto file=config_path(i);size_t count=0;for(auto const& ns:config_tables[i])count+=ns.second.size();
        atomic_write(file,[&](auto const& temp){write_to_locres_file(old,config_tables[i],temp);});config_files.push_back({file,count});
    }
    if (written) atomic_write(output, [&](auto const& temp) {
        if (ext == L".txt") write_to_txt_file(entries,temp,with_source);
        else write_to_locres_file(old,entries,temp);
    });
    if(comparison){
        auto publish=[&](locres_vector const& table,std::wstring const& suffix){
            size_t count=0;for(auto const& ns:table)count+=ns.second.size();
            if(!count)return;
            auto file=comparison_path(output,suffix);
            atomic_write(file,[&](auto const& temp){write_to_locres_file(old,table,temp);});
            comparison->files.push_back({file,count});
        };
        publish(comparison->added_table,L".added.locres");
        publish(comparison->changed_table,L".changed.locres");
        comparison->csv=comparison_path(output,L".comparison.csv");
        atomic_write(comparison->csv,[&](auto const& temp){write_comparison_csv(*comparison,temp);});
    }
    std::optional<std::filesystem::path> native_csv;
    if(!native_scan::results.empty()){
        native_csv=output.parent_path()/(output.stem().wstring()+L".native-candidates.csv");
        if(reference)protect_reference(*reference,*native_csv);
        atomic_write(*native_csv,[&](auto const& temp){
            std::ofstream out(temp,std::ios::binary);out.exceptions(std::ios::failbit|std::ios::badbit);
            out<<"\xEF\xBB\xBF"<<"accepted,namespace,key,source,program,call_rva,target_rva,function_rva,pattern\r\n";
            for(auto const& file:native_scan::results)for(auto const& c:file.candidates)
                out<<(c.accepted?"true":"false")<<','<<csv_field(c.text.ns)<<','<<csv_field(c.text.key)<<','<<csv_field(c.text.s)<<','<<csv_field(file.path)<<','<<c.call_rva<<','<<c.target_rva<<','<<c.function_rva<<','<<csv_field(c.text.method)<<"\r\n";
            out.close();
        });
    }
    atomic_write(report,[&](auto const& temp) {
        std::ofstream out(temp,std::ios::binary); out.exceptions(std::ios::failbit|std::ios::badbit);
        out << "{\"schema_version\":1,\"tool_version\":\"1.9.1\",\"status\":\"" << status << "\",\"input\":" << json(std::filesystem::absolute(input).wstring())
            << ",\"output\":" << json(std::filesystem::absolute(output).wstring()) << ",\"output_written\":" << (written?"true":"false")
            << ",\"elapsed_seconds\":" << elapsed_seconds() << ",\"files_total\":" << files_total
            << ",\"asset_output_scope\":\"assets_only\""
            << ",\"conflict_policy\":\"" << (strict?"error":"skip") << "\",\"stats\":{\"files_scanned\":" << files_scanned
            << ",\"occurrences\":" << texts.size() << ",\"unique_keys\":" << groups.size() << ",\"source_variants\":" << variants_count
            << ",\"duplicates_removed\":" << texts.size()-variants_count << ",\"ready_entries\":" << ready
            << ",\"exported_entries\":" << (written?ready:0) << ",\"conflicts\":" << conflicts
            << ",\"conflict_entries_exported\":" << conflict_entries << ",\"conflict_files\":" << conflict_files.size() << "},\"conflict_outputs\":";
        write_conflict_files(out,conflict_files);
        out<<",\"native_scan\":{\"merged_into_main\":false,\"conflict_groups\":"<<native_conflicts<<",\"pending_occurrences\":"<<native_pending<<",\"files\":[";
        for(size_t i=0;i<native_scan::results.size();++i){
            if(i)out<<',';auto const& file=native_scan::results[i];
            out<<"{\"path\":"<<json(file.path)<<",\"status\":"<<json(file.status)<<",\"functions_analyzed\":"<<file.functions<<",\"accepted_occurrences\":"<<file.accepted<<",\"candidate_occurrences\":"<<file.candidates.size()<<'}';
        }
        out<<"],\"candidates_csv\":";if(native_csv)out<<json(std::filesystem::absolute(*native_csv).wstring());else out<<"null";
        out<<",\"all_candidate_identities\":"<<native_groups.size()<<",\"all_candidate_variants\":"<<native_variants<<",\"locres_outputs\":";
        write_conflict_files(out,native_files);
        out<<"},\"config_scan\":{\"identities\":"<<config_groups.size()<<",\"source_variants\":"<<config_variants<<",\"conflicts\":"<<config_conflicts<<",\"locres_outputs\":";
        write_conflict_files(out,config_files);out<<",\"entries\":[";bool first_config=true;
        for(auto const& [id,variants]:config_groups){if(!first_config)out<<',';first_config=false;write_group(out,id,variants);}
        out<<"],\"files\":[";for(size_t i=0;i<config_scan::files.size();++i){if(i)out<<',';auto const& file=config_scan::files[i];out<<"{\"path\":"<<json(file.path)<<",\"matches\":"<<file.matches<<'}';}
        out<<"]},\"fixed_text_scan\":{\"merged_into_locres\":false,\"records\":"<<fixed_scan::entries.size()<<",\"invariant_records\":"<<invariant_records<<",\"adjacent_records\":"<<adjacent_records<<",\"csv\":";
        if(fixed_csv)out<<json(std::filesystem::absolute(*fixed_csv).wstring());else out<<"null";
        out<<",\"ordinary_records\":"<<fixed_scan::ordinary_records<<",\"all_strings_requested\":"<<(fixed_scan::all_strings?"true":"false")<<",\"limited_assets\":[";
        for(size_t i=0;i<fixed_scan::limited_assets.size();++i){if(i)out<<',';out<<json(fixed_scan::limited_assets[i]);}
        out<<"]},\"entries\":[";
        bool first=true;
        for (auto const& [id, variants] : groups) if (variants.size()==1) {
            if (!first) out << ','; first=false; write_group(out,id,variants);
        }
        out << "],\"conflicts\":["; first=true;
        for (auto const& [id, variants] : groups) if (variants.size()>1) {
            if (!first) out << ','; first=false; write_group(out,id,variants,&conflict_files);
        }
        out << "],\"comparison\":";
        if(reference)write_comparison(out,*reference,*comparison);else out<<"null";
        out << "}\n"; out.close();
    });
    std::cout << "{\"type\":\"result\",\"status\":\"" << status << "\",\"files_scanned\":" << files_scanned
        << ",\"exported_entries\":" << (written?ready:0) << ",\"conflicts\":" << conflicts
        << ",\"conflict_entries_exported\":" << conflict_entries << ",\"conflict_outputs\":";
    write_conflict_files(std::cout,conflict_files);
    std::cout << ",\"elapsed_seconds\":" << elapsed_seconds() << ",\"eta_seconds\":0,\"scan_percent\":100,\"files_total\":" << files_total
        << ",\"output_written\":" << (written?"true":"false") << ",\"report\":" << json(std::filesystem::absolute(report).wstring()) << "}" << std::endl;
    return conflicts || native_conflicts || native_pending || config_conflicts ? 2 : ready || native_only || !config_tables.empty() || !fixed_scan::entries.empty() ? 0 : 3;
}
}
