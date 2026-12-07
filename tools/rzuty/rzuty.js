// Rzuty referencyjne 90° z podglądu 3D broni na tarkovbot.eu/weapon-builder.
// Uruchamiane jako zakładka (bookmarklet) na stronie z podglądem: zbiera 6 rzutów prostokątnych
// (bez perspektywy, jedna skala) i pobiera ZIP: arkusz PNG, arkusz bez tła, 6 rzutów osobno
// (przezroczyste tło, ułożone jak widoki Blendera) i rzuty.json dla zrob_rzutnie.py.
// Zakładkę buduje build.py (wynik: instalacja.html). Nic nie wysyła poza przeglądarkę.
(async () => {
  "use strict";
  const WERSJA = "1.0";
  const DLUGI_BOK_PX = 2048;  // dłuższy wymiar broni w pikselach (ta sama skala we wszystkich rzutach)
  const MAKS_PX = 4096;
  const TLO = "#b8bbbe";  // jasnoszare tło arkusza: ciemny metal dobrze na nim widać

  const info = (msg, blad) => {
    let el = document.getElementById("__rzuty_info");
    if (!el) {
      el = document.createElement("div");
      el.id = "__rzuty_info";
      el.style.cssText = "position:fixed;z-index:2147483647;left:50%;top:16px;transform:translateX(-50%);" +
        "padding:10px 16px;border-radius:6px;font:14px sans-serif;color:#fff;box-shadow:0 2px 8px #0008";
      document.body.appendChild(el);
    }
    el.style.background = blad ? "#a32" : "#264";
    el.textContent = "Rzuty: " + msg;
    clearTimeout(el.__t);
    el.__t = setTimeout(() => el.remove(), blad ? 9000 : 4000);
  };

  // ZIP bez kompresji (PNG i tak są skompresowane). pliki: [[ścieżka, Uint8Array], ...]
  // ZIP-START
  const zrobZip = (pliki) => {
    const crcT = new Uint32Array(256).map((_, n) => { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; return c; });
    const crc = (d) => { let c = 0xffffffff; for (let i = 0; i < d.length; i++) c = crcT[(c ^ d[i]) & 255] ^ (c >>> 8); return (c ^ 0xffffffff) >>> 0; };
    const czesci = [], centr = [];
    let off = 0;
    for (const [n, d] of pliki) {
      const nb = new TextEncoder().encode(n), c = crc(d);
      const lh = new DataView(new ArrayBuffer(30));
      lh.setUint32(0, 0x04034b50, true); lh.setUint16(4, 20, true); lh.setUint16(6, 0x0800, true);
      lh.setUint32(14, c, true); lh.setUint32(18, d.length, true); lh.setUint32(22, d.length, true); lh.setUint16(26, nb.length, true);
      const ch = new DataView(new ArrayBuffer(46));
      ch.setUint32(0, 0x02014b50, true); ch.setUint16(4, 20, true); ch.setUint16(6, 20, true); ch.setUint16(8, 0x0800, true);
      ch.setUint32(16, c, true); ch.setUint32(20, d.length, true); ch.setUint32(24, d.length, true); ch.setUint16(28, nb.length, true);
      ch.setUint32(42, off, true);
      czesci.push(lh, nb, d); centr.push(ch, nb);
      off += 30 + nb.length + d.length;
    }
    const rozmC = centr.reduce((s, x) => s + x.byteLength, 0);
    const kon = new DataView(new ArrayBuffer(22));
    kon.setUint32(0, 0x06054b50, true); kon.setUint16(8, pliki.length, true); kon.setUint16(10, pliki.length, true);
    kon.setUint32(12, rozmC, true); kon.setUint32(16, off, true);
    return new Blob([...czesci, ...centr, kon], { type: "application/zip" });
  };
  // ZIP-END

  try {
    // three.js strony: ten sam moduł, który załadowała strona (mapa importów)
    let url = "https://esm.sh/three@0.176.0";
    const mapa = document.querySelector('script[type="importmap"]');
    if (mapa) { try { url = JSON.parse(mapa.textContent).imports.three || url; } catch (e) { /* domyślny */ } }
    const T = await import(url);

    // Renderer, scena i kamera strony: łapane w najbliższej klatce przez onBeforeRender obiektów
    const P = T.Object3D.prototype;
    const stary = P.onBeforeRender;
    const zlap = await new Promise((ok) => {
      const t = setTimeout(() => ok(null), 3000);
      P.onBeforeRender = function (renderer, scene) {
        if (renderer && renderer.domElement && scene && scene.isScene) { clearTimeout(t); ok({ renderer, scene }); }
      };
      // strona może rysować tylko przy zmianach: zmiana rozmiaru okna wymusza klatkę
      setTimeout(() => window.dispatchEvent(new Event("resize")), 400);
    });
    P.onBeforeRender = stary;
    if (!zlap) throw new Error("nie widzę podglądu 3D. Otwórz broń w Weapon Builderze i spróbuj jeszcze raz.");
    const { renderer: ren, scene } = zlap;

    // Broń: grupa „weapon_*”, inaczej największa grupa z siatkami
    const rozmiar = (o) => new T.Box3().setFromObject(o).getSize(new T.Vector3()).length();
    let bron = scene.children.find((c) => /^weapon_/.test(c.name));
    if (!bron) {
      const kand = scene.children.filter((c) => { let m = false; c.traverse((o) => { if (o.isMesh) m = true; }); return m; });
      kand.sort((a, b) => rozmiar(b) - rozmiar(a));
      bron = kand[0];
    }
    if (!bron) throw new Error("nie znalazłem modelu broni na scenie.");

    // Obrys tylko z widocznych siatek (model ma ukryte LOD1, błyski wylotowe itp.)
    const box = new T.Box3();
    bron.updateWorldMatrix(true, true);
    bron.traverseVisible((o) => {
      if (o.isMesh && o.geometry) {
        if (!o.geometry.boundingBox) o.geometry.computeBoundingBox();
        box.union(o.geometry.boundingBox.clone().applyMatrix4(o.matrixWorld));
      }
    });
    if (box.isEmpty()) throw new Error("model broni nie ma widocznych siatek.");
    const srodek = box.getCenter(new T.Vector3());
    const wym = box.getSize(new T.Vector3());
    const maxWym = Math.max(wym.x, wym.y, wym.z);
    const ppm = Math.min(DLUGI_BOK_PX / maxWym, MAKS_PX / (maxWym * 1.06));  // pikseli na metr
    const marg = 0.02 * maxWym;

    // Osie: model w three.js ma lufę w +Z i górę w +Y. W Blenderze lufa w -Y, góra w +Z:
    // blender = (x, -z, y). Widoki jak w Blenderze (Numpad 1/3/7 i z Ctrl).
    // Lufa w -Y, więc widok Blendera z prawej (+X) pokazuje LEWY bok broni.
    // kier = skąd patrzy kamera (od środka, układ three.js), gora = góra obrazu.
    const WIDOKI = [
      { k: "przod", nazwa: "Przód, wylot lufy (Numpad 1)", kier: [0, 0, 1], gora: [0, 1, 0] },
      { k: "tyl", nazwa: "Tył, kolba (Ctrl+Numpad 1)", kier: [0, 0, -1], gora: [0, 1, 0] },
      { k: "lewy_bok", nazwa: "Lewy bok broni (Blender: Numpad 3)", kier: [1, 0, 0], gora: [0, 1, 0] },
      { k: "prawy_bok", nazwa: "Prawy bok broni (Blender: Ctrl+Numpad 3)", kier: [-1, 0, 0], gora: [0, 1, 0] },
      { k: "gora", nazwa: "Góra (Numpad 7)", kier: [0, 1, 0], gora: [0, 0, -1] },
      { k: "dol", nazwa: "Spód (Ctrl+Numpad 7)", kier: [0, -1, 0], gora: [0, 0, 1] },
    ];

    // Stan strony do przywrócenia
    const stan = {
      size: ren.getSize(new T.Vector2()), pr: ren.getPixelRatio(),
      clear: ren.getClearColor(new T.Color()), alpha: ren.getClearAlpha(),
      bg: scene.background, vis: scene.children.map((c) => c.visible),
    };
    const swiatlo = new T.DirectionalLight(0xffffff, 2.4);
    const pol = new T.HemisphereLight(0xffffff, 0x555555, 1.0);
    const rzuty = {};
    try {
      scene.children.forEach((c) => { if (c !== bron && !c.isLight) c.visible = false; });
      scene.add(swiatlo, swiatlo.target, pol);
      scene.background = null;
      ren.setClearColor(0x000000, 0);
      ren.setPixelRatio(1);
      for (const w of WIDOKI) {
        const kier = new T.Vector3(...w.kier), gora = new T.Vector3(...w.gora);
        const prawo = new T.Vector3().crossVectors(kier.clone().negate(), gora);
        const sz = Math.abs(wym.dot(prawo)) + 2 * marg, wy = Math.abs(wym.dot(gora)) + 2 * marg;
        const px = Math.max(8, Math.round(sz * ppm)), py = Math.max(8, Math.round(wy * ppm));
        const kam = new T.OrthographicCamera(-sz / 2, sz / 2, wy / 2, -wy / 2, 0.001, maxWym * 10);
        kam.position.copy(srodek).addScaledVector(kier, maxWym * 3);
        kam.up.copy(gora);
        kam.lookAt(srodek);
        kam.updateProjectionMatrix();
        kam.updateMatrixWorld();
        swiatlo.position.copy(kam.position).addScaledVector(gora, maxWym).addScaledVector(prawo, -maxWym);
        swiatlo.target.position.copy(srodek);
        swiatlo.target.updateMatrixWorld();
        ren.setSize(px, py, false);
        ren.render(scene, kam);
        const c = document.createElement("canvas");
        c.width = px; c.height = py;
        c.getContext("2d").drawImage(ren.domElement, 0, 0);  // w tym samym zadaniu co render
        rzuty[w.k] = { ...w, canvas: c, sz, wy };
      }
    } finally {
      scene.remove(swiatlo, swiatlo.target, pol);
      scene.children.forEach((c, i) => { if (i < stan.vis.length) c.visible = stan.vis[i]; });
      scene.background = stan.bg;
      ren.setClearColor(stan.clear, stan.alpha);
      ren.setPixelRatio(stan.pr);
      ren.setSize(stan.size.x, stan.size.y, false);
    }

    // Nazwa broni: nagłówek strony, inaczej nazwa grupy
    const naglowek = [...document.querySelectorAll("h1,h2,h3,div,span")]
      .find((e) => e.children.length === 0 && e.offsetParent && /\S/.test(e.textContent) &&
        e.getBoundingClientRect().top < 80 && e.getBoundingClientRect().left > 200 && e.textContent.length < 80);
    const nazwa = (naglowek ? naglowek.textContent : bron.name).trim();
    const plik = nazwa.normalize("NFKD").replace(/[^\w.-]+/g, "_").replace(/^_+|_+$/g, "").slice(0, 60) || "bron";
    const mm = (v) => Math.round(v * 1000);
    const wymB = [wym.x, wym.z, wym.y];  // Blender: X szerokość, Y długość, Z wysokość

    // Arkusz: kolumna A (góra, lewy bok, spód z lufą w lewo, prawy bok), kolumna B (przód, tył)
    const obrot = (c, kat) => {
      const o = document.createElement("canvas");
      const poz = kat % 180 !== 0;
      o.width = poz ? c.height : c.width; o.height = poz ? c.width : c.height;
      const g = o.getContext("2d");
      g.translate(o.width / 2, o.height / 2); g.rotate(kat * Math.PI / 180);
      g.drawImage(c, -c.width / 2, -c.height / 2);
      return o;
    };
    const kolA = [
      [rzuty.gora, obrot(rzuty.gora.canvas, 90)],
      [rzuty.lewy_bok, rzuty.lewy_bok.canvas],
      [rzuty.dol, obrot(rzuty.dol.canvas, -90)],
      [rzuty.prawy_bok, rzuty.prawy_bok.canvas],
    ];
    const kolB = [[rzuty.przod, rzuty.przod.canvas], [rzuty.tyl, rzuty.tyl.canvas]];
    const szA = Math.max(...kolA.map(([, c]) => c.width)), szB = Math.max(...kolB.map(([, c]) => c.width));
    const f = Math.max(1, (szA + szB) / 1600);  // napisy rosną z arkuszem
    const M = Math.round(60 * f), ETYK = Math.round(40 * f), NAGL = Math.round(120 * f);
    const wysKol = (k) => k.reduce((s, [, c]) => s + ETYK + c.height + M / 2, 0);
    const W = M + szA + M + szB + M, H = NAGL + Math.max(wysKol(kolA), wysKol(kolB)) + M;

    const arkusz = (zTlem) => {
      const a = document.createElement("canvas");
      a.width = W; a.height = H;
      const g = a.getContext("2d");
      if (zTlem) { g.fillStyle = TLO; g.fillRect(0, 0, W, H); }
      const tekst = "#1c1c1c";
      const obrys = zTlem ? null : "#ffffffcc";
      const pisz = (t, x, y, rozm, waga) => {
        g.font = `${waga || ""} ${Math.round(rozm * f)}px sans-serif`;
        if (obrys) { g.lineWidth = 4 * f; g.strokeStyle = obrys; g.strokeText(t, x, y); }
        g.fillStyle = tekst; g.fillText(t, x, y);
      };
      pisz(nazwa, M, 55 * f, 36, "bold");
      pisz(`Wymiary obrysu: długość ${mm(wymB[1])} mm, wysokość ${mm(wymB[2])} mm, szerokość ${mm(wymB[0])} mm. ` +
        `Rzuty prostokątne, wspólna skala: ${(ppm / 1000).toFixed(2)} px/mm. Źródło: tarkovbot.eu`, M, 92 * f, 18);
      // podziałka 100 mm (albo 50 / 20 mm dla małych rzeczy)
      const bar = [100, 50, 20, 10].find((d) => d / 1000 * ppm <= szA * 0.4) || 10;
      const bx = W - M - bar / 1000 * ppm, by = 70 * f;
      g.fillStyle = tekst; g.fillRect(bx, by, bar / 1000 * ppm, 8 * f);
      for (let i = 0; i <= bar; i += bar / 10) g.fillRect(bx + i / 1000 * ppm - f, by - (i % (bar / 2) === 0 ? 12 : 6) * f, 2 * f, 12 * f);
      pisz(`${bar} mm`, bx, by + 34 * f, 18);
      const kolumna = (k, x0) => {
        let y = NAGL;
        for (const [r, c] of k) {
          pisz(r.nazwa, x0, y + 28 * f, 22, "bold");
          y += ETYK;
          g.drawImage(c, x0, y);
          y += c.height + M / 2;
        }
      };
      kolumna(kolA, M);
      kolumna(kolB, M + szA + M);
      return a;
    };

    const png = (c) => new Promise((ok) => c.toBlob((b) => b.arrayBuffer().then((x) => ok(new Uint8Array(x))), "image/png"));
    const pliki = [];
    pliki.push([`${plik}_arkusz.png`, await png(arkusz(true))]);
    pliki.push([`${plik}_arkusz_bez_tla.png`, await png(arkusz(false))]);
    const opis = {
      zrodlo: location.href, nazwa, plik, wersja: WERSJA, px_na_metr: ppm,
      wymiary_m: { x: wymB[0], y: wymB[1], z: wymB[2] },
      srodek_m: { x: srodek.x, y: -srodek.z, z: srodek.y },
      widoki: {},
    };
    for (const w of WIDOKI) {
      const r = rzuty[w.k];
      pliki.push([`widoki/${w.k}.png`, await png(r.canvas)]);
      const doB = (v) => [v[0], -v[2], v[1]];  // three.js → Blender
      opis.widoki[w.k] = { plik: `widoki/${w.k}.png`, nazwa: w.nazwa, szer_m: r.sz, wys_m: r.wy,
        szer_px: r.canvas.width, wys_px: r.canvas.height, kier_blender: doB(w.kier), gora_blender: doB(w.gora) };
    }
    pliki.push(["rzuty.json", new TextEncoder().encode(JSON.stringify(opis, null, 2))]);

    const zip = zrobZip(pliki.map(([n, d]) => [`${plik}_rzuty/${n}`, d]));
    window.__rzutyWynik = { nazwa, plik, ppm, wym: wymB, W, H, zip, pliki };
    if (!window.__rzutyBezPobierania) {
      const a = document.createElement("a");
      a.href = URL.createObjectURL(zip);
      a.download = `${plik}_rzuty.zip`;
      document.body.appendChild(a); a.click(); a.remove();
      setTimeout(() => URL.revokeObjectURL(a.href), 60000);
    }
    info(`gotowe: ${plik}_rzuty.zip (${mm(wymB[1])} × ${mm(wymB[2])} × ${mm(wymB[0])} mm)`);
  } catch (e) {
    info(e.message || String(e), true);
    console.error(e);
  }
})();
