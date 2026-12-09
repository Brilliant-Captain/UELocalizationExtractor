import {useI18n} from "../i18n";
const bridge=(window as any).chrome?.webview;
export function AboutCommunity(){
 const {t}=useI18n();
 return <><p className="flex flex-wrap items-center gap-1"><span className="text-muted-foreground">{t("开源地址：")}</span><a id="project-github" href="https://github.com/Brilliant-Captain/UELocalizationExtractor" className="underline underline-offset-4 text-xs break-all" onClick={e=>{e.preventDefault();bridge?.postMessage({type:"openProjectGithub"})}}>https://github.com/Brilliant-Captain/UELocalizationExtractor</a></p><p className="flex flex-wrap items-center gap-1"><span className="text-muted-foreground">Discord：</span><a id="community-discord" href="https://discord.com/invite/2cWbAahVsn" className="underline underline-offset-4 text-xs break-all" onClick={e=>{e.preventDefault();bridge?.postMessage({type:"openDiscord"})}}>https://discord.com/invite/2cWbAahVsn</a></p></>
}
