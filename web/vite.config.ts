import { defineConfig } from "vite";
import { readFileSync } from "node:fs";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";
import { fileURLToPath, URL } from "node:url";
const version=readFileSync(new URL("../VERSION",import.meta.url),"utf8").trim();
if(!/^\d+\.\d+\.\d+$/.test(version))throw new Error("Invalid VERSION.");
export default defineConfig({define:{__APP_VERSION__:JSON.stringify(version)},plugins:[react(),tailwindcss(),{name:"workbench-version",generateBundle(){this.emitFile({type:"asset",fileName:"version.json",source:JSON.stringify({version})});}}],resolve:{alias:{"@":fileURLToPath(new URL("./src",import.meta.url))}},build:{outDir:"dist",emptyOutDir:true},base:"./"});
