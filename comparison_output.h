#pragma once
// Included inside namespace scan, after group/report helpers.
struct ComparisonRow {
    Identity id;
    std::string status;
    ReferenceEntry const* previous;
    Variants const* current;
};
struct ComparisonResult {
    size_t added=0, changed=0, unchanged=0, not_scanned=0, conflicted=0;
    std::vector<ComparisonRow> rows;
    locres_vector added_table, changed_table;
    std::vector<ConflictFile> files;
    std::filesystem::path csv;
};
inline ComparisonResult compare_reference(ReferenceTable const& reference,Groups const& groups){
    ComparisonResult result;
    for(auto const& [id,variants]:groups){
        auto found=reference.entries.find(id);
        auto previous=found==reference.entries.end()?nullptr:&found->second;
        bool matches=previous&&std::any_of(variants.begin(),variants.end(),[&](auto const& item){return crc32::StrCrc32(item.first)==previous->hash;});
        std::string status=!previous?"added":matches?"unchanged":"source_changed";
        if(!previous)++result.added;else if(matches)++result.unchanged;else ++result.changed;
        if(variants.size()>1)++result.conflicted;
        result.rows.push_back({id,status,previous,&variants});
        if(variants.size()==1&&status!="unchanged"){
            auto const& [source,origins]=*variants.begin();
            append_entry(status=="added"?result.added_table:result.changed_table,id,source,origins.front()->src);
        }
    }
    for(auto const& [id,previous]:reference.entries)if(!groups.contains(id)){
        ++result.not_scanned;result.rows.push_back({id,"not_scanned",&previous,nullptr});
    }
    return result;
}
inline std::string csv_field(std::wstring const& value){
    std::string out="\"";for(char c:utf8(value)){if(c=='\"')out+='\"';out+=c;}return out+'\"';
}
inline void write_comparison_csv(ComparisonResult const& result,std::filesystem::path const& path){
    std::ofstream out(path,std::ios::binary);out.exceptions(std::ios::failbit|std::ios::badbit);
    out<<"\xEF\xBB\xBFstatus,namespace,key,baseline_source_hash,baseline_text,current_source_hash,current_source,has_scan_conflict,asset,offset\r\n";
    for(auto const& row:result.rows){
        auto write=[&](std::wstring const& source,FText const* origin){
            out<<row.status<<','<<csv_field(row.id.first)<<','<<csv_field(row.id.second)<<',';
            if(row.previous)out<<hex_hash(row.previous->hash);
            out<<','<<csv_field(row.previous?row.previous->text:L"")<<',';
            if(row.current)out<<hex_hash(crc32::StrCrc32(source));
            out<<','<<csv_field(source)<<','<<(row.current&&row.current->size()>1?"true":"false")<<','<<csv_field(origin?origin->src:L"")<<',';
            if(origin)out<<origin->offset;
            out<<"\r\n";
        };
        if(row.current)for(auto const& [source,origins]:*row.current)for(auto const* origin:origins)write(source,origin);
        else write(L"",nullptr);
    }
    out.close();
}
inline std::filesystem::path comparison_path(std::filesystem::path const& output,std::wstring const& suffix){
    return output.parent_path()/(output.stem().wstring()+suffix);
}
inline void write_comparison(std::ostream& out,ReferenceTable const& reference,ComparisonResult const& result){
    out<<"{\"baseline_path\":"<<json(reference.path.wstring())<<",\"baseline_version\":"<<reference.version
       <<",\"match_method\":\"namespace_key_source_hash\",\"counts\":{\"baseline_entries\":"<<reference.entries.size()
       <<",\"added\":"<<result.added<<",\"source_changed\":"<<result.changed<<",\"unchanged\":"<<result.unchanged
       <<",\"not_scanned\":"<<result.not_scanned<<",\"scan_conflict_groups\":"<<result.conflicted<<"},\"csv\":"<<json(std::filesystem::absolute(result.csv).wstring())
       <<",\"locres_outputs\":";
    write_conflict_files(out,result.files);
    out<<",\"rows\":[";
    bool first=true;
    for(auto const& row:result.rows){
        if(!first)out<<',';first=false;
        out<<"{\"namespace\":"<<json(row.id.first)<<",\"key\":"<<json(row.id.second)<<",\"status\":\""<<row.status
           <<"\",\"has_scan_conflict\":"<<(row.current&&row.current->size()>1?"true":"false")<<",\"baseline\":";
        if(row.previous)out<<"{\"source_hash\":\""<<hex_hash(row.previous->hash)<<"\",\"text\":"<<json(row.previous->text)<<'}';
        else out<<"null";
        out<<",\"current\":";if(row.current)write_group(out,row.id,*row.current);else out<<"null";
        out<<'}';
    }
    out<<"]}";
}
