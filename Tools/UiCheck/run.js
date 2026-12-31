// Derlenmiş arayüzü 1920x1080 headless Chrome'da, oyunu açmadan denetler: node Tools/UiCheck/run.js [görüntü klasörü]
// Önce dotnet build çalışmış olmalıdır; mod klasöründeki .mjs ve .css kullanılır. İki dil ayrı sekmelerde aynı anda çalışır.
const { spawn } = require("child_process");
const fs = require("fs"), os = require("os"), path = require("path");

const root = path.join(__dirname, "..", ".."), id = "TurkishSignBuilder";
const mod = path.join(process.env.CSII_USERDATAPATH, "Mods", id);
const chrome = process.env.CHROME_PATH || "C:/Program Files/Google/Chrome/Application/chrome.exe";
const output = process.argv[2];
const stage = fs.mkdtempSync(path.join(os.tmpdir(), "uicheck-"));
const copy = (from, to) => fs.copyFileSync(from, path.join(stage, to));
copy(path.join(__dirname, "page.html"), "index.html");
copy(path.join(mod, id + ".mjs"), "mod.js");
copy(path.join(mod, id + ".css"), "mod.css");
copy(path.join(process.env.CSII_INSTALLATIONPATH, "Cities2_Data/Content/Game/UI/index.css"), "game.css");
copy(path.join(root, "UI/node_modules/react/umd/react.development.js"), "react.js");
copy(path.join(root, "UI/node_modules/react-dom/umd/react-dom.development.js"), "react-dom.js");

const jobs = [["Turkish", ""], ["English", ""]];
if (output) {
    fs.mkdirSync(output, { recursive: true });
    for (const language of ["Turkish", "English"]) for (const only of ["LaneOverhead/auto-wait", "LaneOverhead/auto-ghost", "auto-refused/DuplicateNearbySign", "lanes/3+1+1+1"]) jobs.push([language, only]);
}

// Arka plandaki sekmenin zamanlayıcıları saniyede bire düşmesin; yoksa aynı denetimler 40 saniye sürer.
const unthrottled = ["--disable-background-timer-throttling", "--disable-renderer-backgrounding", "--disable-backgrounding-occluded-windows"];
const browser = spawn(chrome, ["--headless=new", "--disable-gpu", ...unthrottled, "--allow-file-access-from-files", "--remote-debugging-port=0", `--user-data-dir=${path.join(stage, "profile")}`, "about:blank"]);
let failures = 0, checks = 0, finished = false;
const started = Date.now();
const finish = (code) => {
    if (finished) return;
    finished = true;
    browser.once("exit", () => {
        // Yalnızca bu çalışmanın kendi geçici klasörü.
        try { fs.rmSync(stage, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 }); } catch { /* Chrome dosyayı hâlâ tutuyor olabilir. */ }
        process.exit(code);
    });
    browser.kill();
};
const timeout = setTimeout(() => { console.log("FAILED: timeout"); finish(1); }, 120000);

const run = async (url) => {
    const socket = new WebSocket(url), pending = new Map(), listeners = new Map();
    let next = 0;
    const send = (method, params = {}, sessionId) => new Promise((resolve, reject) => {
        pending.set(++next, (m) => (m.error ? reject(new Error(`${method}: ${m.error.message}`)) : resolve(m.result)));
        socket.send(JSON.stringify({ id: next, method, params, sessionId }));
    });
    socket.onmessage = ({ data }) => {
        const message = JSON.parse(data);
        if (message.id) pending.get(message.id)(message);
        else listeners.get(message.sessionId)?.(message);
    };
    await new Promise((resolve) => (socket.onopen = resolve));

    await Promise.all(jobs.map(async ([language, only]) => {
        const { targetId } = await send("Target.createTarget", { url: "about:blank" });
        const { sessionId } = await send("Target.attachToTarget", { targetId, flatten: true });
        const lines = [];
        const done = new Promise((resolve) => listeners.set(sessionId, ({ method, params }) => {
            if (method === "Runtime.exceptionThrown") {
                lines.push("FAIL exception " + JSON.stringify(params.exceptionDetails).slice(0, 600));
                resolve();
            } else if (method === "Runtime.consoleAPICalled") {
                const text = params.args.map((a) => a.value ?? a.description).join(" ");
                if (text === "DONE") resolve();
                else if (/^(ok|FAIL) /.test(text)) lines.push(text);
                else if (params.type === "error") lines.push("FAIL console " + text.slice(0, 300));
            }
        }));
        await send("Runtime.enable", {}, sessionId);
        await send("Page.enable", {}, sessionId);
        await send("Emulation.setDeviceMetricsOverride", { width: 1920, height: 1080, deviceScaleFactor: 1, mobile: false }, sessionId);
        await send("Page.navigate", { url: `file:///${stage.replace(/\\/g, "/")}/index.html?lang=${language}&only=${encodeURIComponent(only)}` }, sessionId);
        await done;
        if (only) {
            const { data } = await send("Page.captureScreenshot", { clip: { x: 0, y: 0, width: 500, height: 1080, scale: 1 } }, sessionId);
            fs.writeFileSync(path.join(output, `${language}-${only.replace("/", "-")}.png`), Buffer.from(data, "base64"));
            return;
        }

        const failed = lines.filter((l) => l.startsWith("FAIL"));
        checks += lines.length;
        failures += failed.length;
        const bottoms = lines.map((l) => Number(/bottom=(\d+)/.exec(l)?.[1] ?? 0));
        console.log(`${language}: ${lines.length} checks, ${failed.length} failed, lowest panel edge ${Math.max(...bottoms)} px`);
        failed.forEach((l) => console.log(" " + l));
    }));
    clearTimeout(timeout);
    console.log(failures === 0 && checks > 0 ? `ALL PASSED (${checks} checks, ${((Date.now() - started) / 1000).toFixed(1)} s)` : `${failures} of ${checks} FAILED`);
    finish(failures === 0 && checks > 0 ? 0 : 1);
};

let log = "", connected = false;
browser.stderr.on("data", (data) => {
    log += data;
    const url = /ws:\/\/\S+/.exec(log);
    if (!url || connected) return;
    connected = true;
    run(url[0]).catch((error) => { console.log("FAILED: " + error.stack); finish(1); });
});
browser.on("error", (error) => { console.log("FAILED: " + error.message); process.exit(1); });
