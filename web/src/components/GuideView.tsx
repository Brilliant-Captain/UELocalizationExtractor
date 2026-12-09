import {Card} from "@/components/ui/card";
import {useI18n} from "../i18n";
export function GuideView(){const {t}=useI18n();return <div id="guide-view" className="space-y-4"><Card className="p-6 shadow-none"><h2 className="card-title">{t("从提取到补丁")}</h2>{[
["1 / 解包","选择游戏容器，完成解包与 AES 检测。字体会自动分离到同级 .fonts 工程。"],
["2 / 自动提取","进入批量回填页，选择资源目录和待译表输出目录，点击自动提取全部文本候选。"],
["3 / 填写译文","翻译生成的 CSV 中 translation 列；保留 asset、offset、source 和 source_sha256。空译文会跳过。"],
["4 / 回填打包","预检后批量回填并打包。普通字符串可能是逻辑名称，应先复核用途；失败原因逐项显示。"]
].map(([title,text])=><div key={title} className="mt-4"><h3 className="text-sm font-semibold">{t(title)}</h3><p className="help">{t(text)}</p></div>)}</Card><Card className="p-6 shadow-none"><h2 className="card-title">{t("翻译格式")}</h2><p className="help">{t("翻译格式页支持 CSV 转 PO 和 PO 上下文修正，无需安装 Python 或 Translate Toolkit。")}</p><p className="help">{t("CSV 三列依次为 Key、SourceString、TranslationString。表头会自动识别，支持引号、多行文本和空译文。")}</p><p className="help">{t("批量回填的偏移工作表继续在原页面处理；本页用于带有 Unreal Key 的词表。")}</p></Card><Card className="p-6 shadow-none"><h2 className="card-title">{t("补丁打包")}</h2><p className="help">{t("字体替换完成后点击“用于补丁打包”，选择翻译完成的 locres，预览层级后生成单 PAK 或 IoStore MOD。")}</p><p className="help">{t("译文默认放入 游戏顶层名/Content/Localization/Game/en/Game.locres；字体使用替换后的原路径。")}</p><p className="help">{t("IoStore 输出同名 PAK、UTOC、UCAS，三个文件一起使用；译文与字体保存在配套 PAK。")}</p></Card><Card className="p-6 shadow-none"><h2 className="card-title">{t("语言与范围")}</h2>{["左侧界面语言可随时切换中文与 English，重启后恢复选择。","资源、配置、原生程序的 locres 分开输出；无键候选在 CSV 中，保持来源与身份。","字体页读取 .fonts 工程，选择一个字体，批量替换后保留所有原名和层级。","提取覆盖的是受支持的静态格式。动态生成文字、图片文字和未知结构仍需对应解析器；报告会标出候选预算。"].map(v=><p className="help" key={v}>{t(v)}</p>)}</Card></div>}

