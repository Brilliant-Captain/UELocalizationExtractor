import {Resvg} from "@resvg/resvg-js";
import fs from "node:fs";
const svg=fs.readFileSync("../gui/Assets/unreal-engine.svg","utf8").replace("<g fill-rule=","<rect width=\"128\" height=\"128\" rx=\"22\" fill=\"#202329\"/><g fill=\"white\" fill-rule=");
fs.writeFileSync("../gui/Assets/unreal-engine.png",new Resvg(svg,{fitTo:{mode:"width",value:256}}).render().asPng());
