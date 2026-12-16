import {translate} from '../i18n';
const zh:Record<string,string>={
 'Terminology validation saved':'术语校验设置已保存。',
 'partial_output':'部分条目已保存',
 'Valid terminology entries have been saved. Only unresolved entries will be retried.':'合格术语已保存并显示，仅重试尚未通过检查的条目。',
 'Some entries still need review. Valid terminology has been saved; retry extraction to continue.':'部分条目仍需复核，合格术语已经保存；再次提取可继续处理剩余条目。',
 'The model returned an invalid terminology structure. This batch remains pending.':'模型返回的术语结构不符合要求，正在缩小批次重试。',
 'The model returned an invalid terminology structure. This batch remains pending. Retry extraction; see request details for the exact format error.':'模型返回的术语结构不符合要求，本批仍保留待处理。可重新尝试，并在请求详情查看具体格式错误。',

 'Translation accepted and locked':'译文已采用并锁定。','invalid_output':'输出格式不符','Enter a nonempty translation without NUL characters, or choose Leave blank.':'请填写有效译文，或选择“明确留空”。','The model returned translations instead of source=target terminology. This batch is still pending. Use a smaller batch or a model that follows term extraction instructions, then retry.':'模型返回了整句译文，没有按“原文=译名”提取术语。本批未标记完成；请缩小批次或更换模型后重试。',

 'Output budget exceeds the known model limit.':'输出预算超过已识别的模型限制，请调整后再运行。',
 'Model parameter limits updated':'模型能力与预算已更新','Invalid automatic parameter settings.':'自动参数设置超出范围，请检查保护上限、预留和手填限制。','Request budgets exceed the software protection limits.':'请求预算超过软件保护上限，请在高级设置中调整。','Locked output budget exceeds the model or software limit.':'锁定的输出预算超过当前模型窗口或保护上限，请减小输出或解除锁定。','The context window is too small for the reserved budget.':'当前上下文不足以容纳输出与预留，请调整预算。','Model capability metadata requires valid credentials.':'读取模型能力需要有效凭据，请检查密钥。','Model capability metadata exceeds 8 MiB.':'型号能力数据过大，请检查接口。',

 'format_probe':'输出格式检测','batch.probe':'兼容性检测','Provider profile deleted':'API 配置及保存的密钥已删除','Invalid output format mode.':'输出格式模式无效。','Requested output format is not supported.':'接口明确不支持当前输出格式。','Invalid output format probe result.':'格式检测返回的条目映射无效。','Output format support changed. Test the connection again.':'接口的输出格式支持已变化，请重新测试连接。','Format probe output was truncated. Increase the output limit and test again.':'格式检测输出被截断，请提高输出上限后重新测试。','No output format produced a valid ID mapping. Check the model or prompt before translating.':'各输出模式均未返回有效条目映射，请检查模型后再翻译。',

 'Prompt template saved':'提示词模板已全局保存','Prompt template deleted':'已从模板库删除；当前项目的提示词内容保留。','Provider profile saved':'平台与模型配置已保存','Invalid prompt template library.':'提示词模板库无效。','Invalid prompt template.':'请检查模板名称、内容和类别。','Unknown prompt template.':'提示词模板不存在，请刷新后重试。','Built-in templates are read-only. Save a copy.':'内置模板保留原样，请另存为自定义模板。','A prompt template with this name already exists.':'该类别中已有同名模板，请换个名称。','Prompt template library is full.':'模板库已达到 200 项上限，请删除不再使用的自定义模板。','Provider profile limit reached.':'已达到 30 组配置上限。','Unknown provider profile.':'平台配置不存在，请刷新后重试。',
 'batch.automatic':'自动组批','batch.configured':'按设置上限','batch.input':'输入预算限制','batch.output':'输出预算限制','batch.adaptive':'自动恢复批次','batch.remaining':'剩余条目数量',
 'thinking.minimal':'极低强度思考','thinking.medium':'中等强度思考','thinking.xhigh':'超高强度思考','This reasoning level is not supported by the selected protocol.':'当前推理协议不支持这个档位，请选择支持的档位。','Choose a reasoning protocol for this endpoint, or use the provider default.':'请为这个接口选择推理适配方式，或使用服务商默认。','The model does not advertise this reasoning level. Choose a supported level or provider default.':'接口返回的型号能力不包含这个档位，请选择支持的档位或服务商默认。','This model requires reasoning. Choose low effort or provider default.':'这个型号要求启用推理，请选择低强度或服务商默认。',
 'thinking.default':'服务商默认思考模式','thinking.disabled':'已关闭思考','thinking.low':'低强度思考','thinking.high':'高强度思考','thinking.max':'最高强度思考',
 'Refresh the selection before applying changes.':'请刷新并重新选择要批量修改的条目。','Selection belongs to a different project.':'选中条目属于其他项目，请重新选择。','Select entries first.':'请先选择条目。','Selection changed. Refresh before applying.':'选中条目已变化，请刷新后重新选择。',

 idle:'准备就绪',running:'运行中',paused:'已暂停',complete:'已完成',pending:'等待中',success:'成功',error:'错误',unknown:'结果待确认',truncated:'输出被截断',review_pending:'等待审校',translate:'翻译',review:'审校',terms:'术语提取',connection:'连接测试',manual:'人工编辑','previous version':'上个版本','AI suggestion':'AI 建议','Noise rule':'命中噪音规则','Source changed':'原文已变化','Manual intentional blank':'人工明确留空','Imported intentional blank':'导入的明确留空',
 'OpenAI compatible':'OpenAI 兼容接口','Connection succeeded':'连接成功','Settings saved':'设置已保存','Entry updated':'条目已更新','Term saved':'术语已保存','Candidates accepted':'已采用通过校验的候选','Change undone':'已撤销上次修改','Glossary imported':'术语已导入','Global glossary saved':'全局术语已保存',
 'Choose a model.':'请先选择或填写模型名称。','Choose an AI project folder.':'请选择 AI 项目文件夹。','Create or open an AI project first.':'请先创建或打开 AI 项目。','Project exists. Open it to continue.':'这个目录已有项目，请使用“打开项目”继续。','Invalid project.':'项目数据无效，请检查选择的目录。','Unsupported project schema.':'此项目格式暂不支持。','Invalid settings.':'设置内容无效。','Invalid project settings.':'项目设置不完整或超出支持范围。','Invalid application AI settings.':'软件的 AI 全局配置无效，请检查配置文件。','Invalid API key format.':'API 密钥格式有误，请清除换行符。','Invalid provider ID.':'提供商配置标识无效。',
 'Use HTTPS, or HTTP on localhost, without credentials in the URL.':'接口地址请使用 HTTPS；本机服务支持 HTTP。密钥请填写在 API 密钥框内。',
 'Provider limits are outside the supported range.':'调用参数超出范围：每批 1–10000 条，输入预算 512–4000000，输出上限 128–1000000，每分钟 1–600 次，重试 0–4 次；价格和预算应为非负数。',
 'Prompt exceeds input budget. Reduce the batch or context, or increase the budget.':'完整提示词超过输入预算。请缩小批次、精简背景或提高输入预算。',
 'Set both token prices before enabling a cost budget.':'启用费用预算前，请填写输入和输出单价。',
 'Task budget reached; no new request was sent.':'已达到本次任务的费用预算，后续请求已暂停。调整预算后可继续。',
 'Response truncated. Reduce batch size or increase output budget.':'模型输出达到本次上限，回复被截断。请缩小批次或提高输出上限后继续。',
 'Settings changed. Start a new task to use the new settings.':'模型、项目背景、规则或术语已变化，请开始新任务以使用新设置。批次、输出上限和费用预算可直接调整后续跑。',
 'Task paused. Progress saved.':'任务已暂停，已完成的进度已保存。',
 'Task queue differs from source entries.':'任务队列与原文条目不一致，请重新导入原文。',
 'AI review is still pending.':'该条译文仍在等待 AI 审校，请完成审校或人工编辑后采用。',
 'Request cancelled or timed out; provider billing may have occurred.':'请求已取消或超时，进度已保存；提供商可能已处理并计费，请结合用量记录检查。',
 'Network error; provider billing may have occurred.':'网络请求未完成；提供商可能已收到请求，请检查连接后继续。',
 'Provider response exceeds 8 MiB.':'提供商回复超过 8 MiB，请缩小批次。','Invalid provider response':'提供商回复格式异常，请检查接口地址、模型及请求详情。',
 'Model list exceeds limit.':'模型列表超过读取上限，请手动填写模型名。','Expected a JSON object.':'模型应返回 JSON 对象。','Duplicate, unknown or invalid response ID.':'模型返回了重复、未知或格式无效的条目标识。','Missing response ID':'模型回复遗漏了该条文本。',
 'Glossary changed. Refresh the selection before applying changes.':'术语库已更新，请重新选择词条。','Select terms first.':'请先选择术语。','Choose a JSON or CSV glossary file.':'请选择 JSON 或 CSV 术语文件。','Choose a glossary path different from the source file.':'请另选术语保存位置，保留原文文件。',
 'Missing term extraction IDs. Retry to continue this batch.':'术语提取回复遗漏了部分条目，再次提取将继续本批次。',
 'Empty translation':'译文为空','Embedded NUL':'译文包含无效的空字符','Tags / placeholders / line breaks differ':'标签、占位符或换行与原文不一致','Tag sequence differs':'标签顺序与原文不一致','Numbers differ':'数字与原文不一致','Unclosed placeholder.':'原文占位符未闭合，请复核。','Protected token missing or duplicated.':'受保护的格式标记缺失或重复。','Unknown protected token.':'回复出现了未知的格式标记。',
 'Pause the AI task before changing project data.':'请先暂停 AI 任务，再修改项目设置。','Pause the AI task first.':'请先暂停 AI 任务。','Source changed. Import the new source as a new project version.':'原文文件已在磁盘上变化，请通过“更新原文词表”导入新版。','Source changed during import.':'导入期间原文文件发生变化，请重新导入。','Project changed. Refresh before applying this edit.':'项目已更新，请刷新后再保存本次编辑。',
 'Resolve AI validation issues first.':'请先处理 AI 译文的校验问题。','AI source snapshot differs from workbench.':'AI 使用的原文快照与工作台内容不一致。','Workbench changed since the AI snapshot. Reopen the source or export the AI result separately.':'工作台在创建 AI 快照后已有修改，请重新建立快照或单独导出 AI 结果。',
 'Save the current text workbench before opening the AI output.':'请先保存文本工作台的修改，再打开 AI 输出。','Open a source locres in the text workbench first.':'请先在文本工作台打开原文词表。','Open the source workbench first.':'请先打开对应的原文工作台。','Finish the workbench edit first.':'请先完成工作台中的编辑。','Finish the current workbench edit first.':'请先完成当前工作台编辑。','No source entries selected.':'当前没有可发送的原文条目。',
 'Unresolved entries remain. Review them or export a draft snapshot.':'还有待处理条目，请完成复核，或选择“导出草稿快照”。','Locres readback failed.':'词表写入后的回读校验未通过。','Context file exceeds 1 MiB.':'简介或规则文件超过 1 MiB。','Glossary exceeds 8 MiB.':'术语文件超过 8 MiB。','Glossary CSV requires source and target columns.':'术语 CSV 需要原文和译文列。','Glossary column count mismatch.':'术语 CSV 的列数不一致。','Duplicate CSV identity.':'CSV 中存在重复的条目标识。','Invalid glossary.':'术语表数据无效。','Invalid term.':'术语内容无效。','Invalid term text or status.':'请检查术语原文、译名和状态。',
 'Unknown entry action.':'条目操作无效。','Unknown AI operation.':'AI 操作无效。','Unknown request.':'请求记录不存在。',
 'Unsupported locres version.':'暂不支持这个词表版本。','Invalid locres string pool offset.':'词表字符串池位置无效。','Invalid locres string index.':'词表字符串索引无效。','Duplicate locres namespace/key.':'词表包含重复的命名空间与名称。','Locres entry count mismatch.':'词表条目数量不一致。','Unterminated Unreal string.':'词表字符串缺少结束标记。'
};
const http:Record<string,string>={'400':'请求参数不被接受，请检查模型、输出上限和 JSON 模式。','401':'认证失败，请检查 API 密钥。','403':'访问被拒绝，请检查模型权限及接口地址。','404':'接口或模型不存在，请检查地址和模型名。','429':'请求频率或额度已达限制，请检查提供商配额后继续。'};
export function aiMessage(value:string|undefined,language:string):string {
 const probes=value?.split(/;\s*/).map(part=>/^(json_schema|json_object|prompt):(validated|unsupported|invalid_output)$/.exec(part));
 if(probes?.length&&probes.every(Boolean)){
  const formats:Record<string,[string,string]>={json_schema:['JSON Schema','JSON Schema'],json_object:['JSON 对象','JSON object'],prompt:['仅提示词','Prompt only']};
  const states:Record<string,[string,string]>={validated:['已通过','validated'],unsupported:['接口未支持','unsupported'],invalid_output:['返回格式不符','invalid output']};
  const index=language==='en'?1:0;return probes.map(p=>formats[p![1]][index]+' · '+states[p![2]][index]).join('；');
 }

 if(value?.startsWith('operation.')){const names:Record<string,[string,string]>={validation:['正在保存校验设置','Saving validation settings'],accept:['正在校验并采用译文','Checking and accepting translations'],setTermStatus:['正在保存术语状态','Saving glossary statuses'],adoptTerms:['正在导入术语','Importing glossary'],importTerms:['正在读取术语','Reading glossary'],deleteTerms:['正在删除所选术语','Deleting selected terms'],export:['正在导出译文','Exporting translations'],exportTerms:['正在导出术语','Exporting glossary'],undo:['正在撤销修改','Undoing changes'],open:['正在打开项目','Opening project'],create:['正在创建项目','Creating project'],settings:['正在保存设置','Saving settings'],updateSource:['正在更新原文','Updating source'],reuse:['正在复用译文','Reusing translations'],extractTerms:['正在提取术语','Extracting terminology'],run:['正在处理翻译任务','Processing translations']};const name=names[value.slice(10)]||['正在处理项目操作','Processing project operation'];return name[language==='en'?1:0];}
 if(!value)return '';if(language==='en')return ({'batch.automatic':'Automatic batching','batch.configured':'Configured batch limit','batch.input':'Input capacity','batch.output':'Output capacity','batch.adaptive':'Adaptive recovery','batch.remaining':'Remaining entries'} as Record<string,string>)[value]||translate('en',value);if(zh[value])return zh[value];
 let accepted=value.match(/^Accepted translations: (\d+); remaining review: (\d+)$/);if(accepted)return `已采用 ${accepted[1]} 条译文，仍有 ${accepted[2]} 条待复核。`;
 let partial=value.match(/^Terminology entries kept: (\d+); pending: (\d+)\./);if(partial)return `已保存 ${partial[1]} 条，另有 ${partial[2]} 条待重试或复核。`;
 let split=value.match(/^Invalid output batch split: (\d+) -> (\d+)$/);if(split)return `回复格式有误，已将每批 ${split[1]} 条缩小为 ${split[2]} 条重试。`;
 let m=value.match(/^Single entry truncated \(limit=(\d+), action=(\w+)\): ([\s\S]*)$/);
 if(m)return `单条文本的${zh[m[2]]||m[2]}输出仍被截断（上限 ${m[1]}，条目 ${m[3]}）。已保存进度，请在“模型与提示词”提高输出上限、保存后继续。`;
 m=value.match(/^Truncated batch split: (\d+) -> (\d+)$/);if(m)return `输出被截断，已将每批 ${m[1]} 条自动缩小为 ${m[2]} 条并重试。`;
 m=value.match(/^Output limit reached: (\d+)$/);if(m)return `模型输出达到本次 ${m[1]} 的上限。`;
 m=value.match(/^(?:Provider returned HTTP |Model list: HTTP )(\d+)/);if(m)return `接口返回 ${m[1]}：${http[m[1]]||(Number(m[1])>=500?'提供商服务暂时异常，请稍后重试。':'请检查接口配置和请求详情。')}`;
 m=value.match(/^HTTP (\d+)$/);if(m)return `接口状态 ${m[1]}${http[m[1]]?'：'+http[m[1]]:''}`;
 m=value.match(/^Deleted terms: (\d+)$/);if(m)return `已删除 ${m[1]} 个术语，可撤销。`;
 m=value.match(/^Updated term statuses: (\d+)$/);if(m)return `已保存 ${m[1]} 个术语的状态，可一次撤销。`;
 m=value.match(/^Updated entries: (\d+)$/);if(m)return `已批量修改 ${m[1]} 条，可一次撤销。`;
 m=value.match(/^Reused entries: (\d+)$/);if(m)return `已复用 ${m[1]} 条译文。`;
 const prefixes:Record<string,string>={'Terminology: ':'术语不一致：','Ambiguous term: ':'术语存在歧义：','Deprecated term: ':'使用了不推荐的译名：','Resolve validation issues before export: ':'导出前请处理校验问题：'};
 for(const [prefix,label] of Object.entries(prefixes))if(value.startsWith(prefix))return label+value.slice(prefix.length);
 if(value.startsWith('Invalid JSON / ID mapping: '))return '模型回复的 JSON 格式或条目标识有误，请查看请求详情后重试。';
 return translate('zh-CN',value);
}
export const chinesePrompt='你是一名游戏本地化译者。准确翻译游戏文本，保留原意、语气、数字和全部受保护标记。遵循提供的项目规则与术语。仅返回 JSON 对象，将每个请求 ID 映射到对应译文。';
export const chineseReviewPrompt='检查已有译文的漏译、否定关系、术语和语气。准确的内容保持原样，仅修正有问题的表达。保留全部受保护标记，仅返回以请求 ID 为键、修订译文为值的 JSON 对象。';
