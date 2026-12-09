/*
 * FINPALS server script (Unity Cloud Code, script name "finpals").
 * One String parameter "req" (JSON): { action: "...", ...fields }.
 * Returns an object; expected problems come back as { err: "code" } (the app turns codes into words).
 *
 * Storage (Cloud Save):
 *   custom "reef"        key "index"   newest-first list of REEF posts (no pictures), max 150
 *   custom "fc_XX"       key CODE      friend code -> player id (bucketed by the first 2 letters)
 *   player PROTECTED     me            { code, name }
 *                        photos        [ ids of my REEF posts ] (newest 8 kept)
 *                        ph_<id>       { img, th } one REEF picture (base64 PNG, ~480x270) + its 120x67 thumbnail
 *                        tank          { img, fish:[{n,s,lv}], name, t } my tank postcard for friends
 *                        friends       [ player ids ] (mutual, max 50)
 *                        inbox         [ { k: "feed"|"egg", from: name, t } ] gifts waiting for me
 *                        sent          { "<id>_<kind>": dayNumber } my daily gift limits
 *                        likes         [ post ids I liked ]      reports  [ post ids I reported ]
 *                        reef_day      { day, n, last } posting limits
 * Protected items are only written here (server authority), so a modified app can't post text,
 * swap a picture after posting, or spam gifts.
 */
const { DataApi } = require("@unity-services/cloud-save-1.4");

const CAPTIONS = 16;               // FinpalsOnline.Captions.Length
const NAME_A = ["BUBBLY", "SUNNY", "SPARKLY", "SLEEPY", "HAPPY", "COZY", "BRAVE", "GIGGLY", "MISTY", "CORAL", "TIDAL",
  "LUCKY", "SNAPPY", "DREAMY", "ZIPPY", "GENTLE", "PEARLY", "GOLDEN", "MOSSY", "STARRY"];
const NAME_B = ["OTTER", "GUPPY", "TURTLE", "CRAB", "SEAHORSE", "OCTOPUS", "STARFISH", "SHRIMP", "PUFFER", "DOLPHIN",
  "WHALE", "SEAL", "BETTA", "GOLDFISH", "JELLY", "CLAM", "MANTA", "PENGUIN", "NARWHAL", "MINNOW"];
const CODE_CHARS = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // no 0/O/1/I
const MAX_IMG = 700000;            // base64 characters (~520 KB PNG; the tank postcard is a 960x270 panorama)
const MAX_THUMB = 60000;           // the gallery thumbnail (~120x67 PNG)
const MAX_POSTS = 150, MY_PHOTOS = 8, HIDE_AT = 3, PER_DAY = 10, GAP_SEC = 60, MAX_FRIENDS = 50, MAX_INBOX = 30;

module.exports = async ({ params, context, logger }) => {
  const api = new DataApi(context);
  const pid = context.projectId, me = context.playerId;
  let req;
  try { req = JSON.parse(params.req || "{}"); } catch (e) { return { err: "bad" }; }
  const now = Math.floor(Date.now() / 1000), day = Math.floor(now / 86400);

  // ---- storage helpers ------------------------------------------------------------------------
  const one = (r) => (r && r.data && r.data.results && r.data.results.length ? r.data.results[0] : null);
  const getP = async (player, key) => { const it = one(await api.getProtectedItems(pid, player, [key])); return it ? { value: it.value, lock: it.writeLock } : { value: undefined, lock: undefined }; };
  const setP = (player, key, value, lock) => api.setProtectedItem(pid, player, lock ? { key, value, writeLock: lock } : { key, value });
  const delP = (player, key) => api.deleteProtectedItem(key, pid, player).catch(() => {});
  const getC = async (id, key) => { const it = one(await api.getCustomItems(pid, id, [key])); return it ? { value: it.value, lock: it.writeLock } : { value: undefined, lock: undefined }; };
  const setC = (id, key, value, lock) => api.setCustomItem(pid, id, lock ? { key, value, writeLock: lock } : { key, value });
  // read-modify-write with the write lock; mutate returns the new value (or undefined = no change)
  async function update(get, set, mutate) {
    for (let i = 0; i < 5; i++) {
      const cur = await get();
      const next = mutate(cur.value);
      if (next === undefined) return cur.value;
      try { await set(next, cur.lock); return next; }
      catch (e) { if (e && e.response && e.response.status === 409) continue; throw e; }
    }
    throw new Error("busy");
  }
  const updP = (player, key, mutate) => update(() => getP(player, key), (v, l) => setP(player, key, v, l), mutate);
  const updIndex = (mutate) => update(() => getC("reef", "index"), (v, l) => setC("reef", "index", v, l), mutate);

  const validName = (n) => typeof n === "string" && n.split(" ").length === 2 && NAME_A.includes(n.split(" ")[0]) && NAME_B.includes(n.split(" ")[1]);
  const validImg = (s, max = MAX_IMG) => typeof s === "string" && s.length > 100 && s.length <= max && s.startsWith("iVBOR");
  async function myProfile() { return (await getP(me, "me")).value || null; }
  async function nameOf(player) { const p = (await getP(player, "me")).value; return p && p.name ? p.name : "A FRIEND"; }
  async function areFriends(a, b) { const f = (await getP(a, "friends")).value || []; return f.includes(b); }

  switch (req.action) {
    // ---- profile & friend code ----------------------------------------------------------------
    case "hello": {
      let prof = await myProfile();
      if (!prof || !prof.code) {
        let code = null;
        for (let i = 0; i < 8 && !code; i++) {
          let c = "";
          for (let k = 0; k < 6; k++) c += CODE_CHARS[Math.floor(Math.random() * CODE_CHARS.length)];
          if ((await getC("fc_" + c.slice(0, 2), c)).value === undefined) code = c;
        }
        if (!code) return { err: "busy" };
        await setC("fc_" + code.slice(0, 2), code, { p: me });
        prof = { code, name: validName(req.name) ? req.name : "HAPPY GUPPY" };
      }
      if (validName(req.name)) prof.name = req.name;
      await setP(me, "me", prof);
      return { code: prof.code, name: prof.name };
    }

    // ---- THE REEF -----------------------------------------------------------------------------
    case "reef_post": {
      const cap = Number(req.cap) | 0;
      if (cap < 0 || cap >= CAPTIONS || !validImg(req.img)) return { err: "bad" };
      const prof = await myProfile();
      if (!prof) return { err: "bad" };
      const lim = (await getP(me, "reef_day")).value || { day, n: 0, last: 0 };
      if (lim.day !== day) { lim.day = day; lim.n = 0; }
      if (now - lim.last < GAP_SEC) return { err: "too_soon" };
      if (lim.n >= PER_DAY) return { err: "day_limit" };
      const id = now.toString(36) + Math.floor(Math.random() * 1296).toString(36);
      const th = validImg(req.th, MAX_THUMB) ? req.th : null;
      await setP(me, "ph_" + id, th ? { img: req.img, th } : { img: req.img });
      lim.n++; lim.last = now;
      await setP(me, "reef_day", lim);
      let dropped = [];
      await updP(me, "photos", (v) => { const l = [id].concat(v || []); dropped = l.slice(MY_PHOTOS); return l.slice(0, MY_PHOTOS); });
      for (const d of dropped) await delP(me, "ph_" + d);
      await updIndex((v) => {
        let l = (v && v.posts) || [];
        l = l.filter((p) => !dropped.includes(p.id));
        l.unshift({ id, p: me, n: prof.name, c: cap, t: now, l: 0, r: 0 });
        return { posts: l.slice(0, MAX_POSTS) };
      });
      return { id };
    }
    case "reef_list": {
      const idx = (await getC("reef", "index")).value;
      let l = ((idx && idx.posts) || []).filter((p) => p.r < HIDE_AT);
      if (req.sort === "top") l = l.slice().sort((a, b) => b.l - a.l || b.t - a.t);
      if (req.mine) l = l.filter((p) => p.p === me);
      const page = Math.max(0, Number(req.page) | 0), per = Math.min(12, Math.max(1, Number(req.per) | 0 || 12));
      const likes = (await getP(me, "likes")).value || [];
      const out = l.slice(page * per, page * per + per).map((p) => ({ id: p.id, p: p.p, n: p.n, c: p.c, t: p.t, l: p.l, liked: likes.includes(p.id), mine: p.p === me }));
      // thumbnails ride along with the list (one call per page, ~15 KB each) unless the app already has them
      const have = Array.isArray(req.have) ? req.have : [];
      for (const o of out) {
        if (have.includes(o.id)) continue;
        const ph = (await getP(o.p, "ph_" + o.id)).value;
        if (ph && ph.th) o.th = ph.th;
      }
      return { posts: out, more: l.length > (page + 1) * per };
    }
    case "reef_image": {
      const idx = (await getC("reef", "index")).value;
      const post = ((idx && idx.posts) || []).find((p) => p.id === req.id);
      if (!post || post.r >= HIDE_AT) return { err: "gone" };
      const ph = (await getP(post.p, "ph_" + post.id)).value;
      return ph ? { img: ph.img } : { err: "gone" };
    }
    case "reef_like": {
      let fresh = false;
      await updP(me, "likes", (v) => { const l = v || []; if (l.includes(req.id)) return undefined; fresh = true; return [req.id].concat(l).slice(0, 400); });
      let likes = 0;
      const idx = await updIndex((v) => {
        const l = (v && v.posts) || []; const p = l.find((x) => x.id === req.id);
        if (!p) return undefined;
        if (fresh) p.l++;
        likes = p.l; return fresh ? { posts: l } : undefined;
      });
      if (!idx) return { err: "gone" };
      return { likes };
    }
    case "reef_report": {
      let fresh = false;
      await updP(me, "reports", (v) => { const l = v || []; if (l.includes(req.id)) return undefined; fresh = true; return [req.id].concat(l).slice(0, 400); });
      if (fresh) {
        await updIndex((v) => { const l = (v && v.posts) || []; const p = l.find((x) => x.id === req.id); if (!p || p.p === me) return undefined; p.r++; logger.info("reef report " + p.id + " -> " + p.r); return { posts: l }; });
      }
      return { ok: true };
    }
    case "reef_delete": {
      await updIndex((v) => { const l = (v && v.posts) || []; const n = l.filter((p) => !(p.id === req.id && p.p === me)); return n.length === l.length ? undefined : { posts: n }; });
      await updP(me, "photos", (v) => { const l = v || []; return l.includes(req.id) ? l.filter((x) => x !== req.id) : undefined; });
      await delP(me, "ph_" + req.id);
      return { ok: true };
    }

    // ---- FRIENDS ------------------------------------------------------------------------------
    case "tank_publish": {
      if (!validImg(req.img)) return { err: "bad" };
      const fish = (Array.isArray(req.fish) ? req.fish : []).slice(0, 30).map((f) => ({
        n: String(f.n || "").replace(/[^A-Za-z ]/g, "").slice(0, 14), s: String(f.s || "").replace(/[^a-z_]/g, "").slice(0, 20), lv: Math.max(0, Math.min(99, Number(f.lv) | 0)) }));
      const prof = await myProfile();
      await setP(me, "tank", { img: req.img, fish, name: prof ? prof.name : "A FRIEND", t: now });
      return { ok: true };
    }
    case "friend_add": {
      const code = String(req.code || "").toUpperCase().replace(/[^A-Z0-9]/g, "");
      if (code.length !== 6) return { err: "no_code" };
      const hit = (await getC("fc_" + code.slice(0, 2), code)).value;
      if (!hit || !hit.p) return { err: "no_code" };
      if (hit.p === me) return { err: "self" };
      const mine = (await getP(me, "friends")).value || [];
      const theirs = (await getP(hit.p, "friends")).value || [];
      if (!mine.includes(hit.p) && mine.length >= MAX_FRIENDS) return { err: "full" };
      if (!theirs.includes(me) && theirs.length >= MAX_FRIENDS) return { err: "full" };
      await updP(me, "friends", (v) => { const l = v || []; return l.includes(hit.p) ? undefined : l.concat([hit.p]); });
      await updP(hit.p, "friends", (v) => { const l = v || []; return l.includes(me) ? undefined : l.concat([me]); });
      return { id: hit.p, name: await nameOf(hit.p) };
    }
    case "friend_remove": {
      await updP(me, "friends", (v) => { const l = v || []; return l.includes(req.id) ? l.filter((x) => x !== req.id) : undefined; });
      if (typeof req.id === "string") await updP(req.id, "friends", (v) => { const l = v || []; return l.includes(me) ? l.filter((x) => x !== me) : undefined; });
      return { ok: true };
    }
    case "friend_list": {
      const ids = (await getP(me, "friends")).value || [];
      const sent = (await getP(me, "sent")).value || {};
      const out = [];
      for (const id of ids) {
        const prof = (await getP(id, "me")).value;
        out.push({ id, name: prof && prof.name ? prof.name : "A FRIEND", fed: sent[id + "_feed"] === day, egg: sent[id + "_egg"] === day });
      }
      return { friends: out };
    }
    case "friend_tank": {
      if (!(await areFriends(me, req.id))) return { err: "not_friends" };
      const tank = (await getP(req.id, "tank")).value;
      if (!tank) return { err: "no_tank" };
      if (Number(req.since) === tank.t) return { same: true, fish: tank.fish || [], name: tank.name, t: tank.t };   // the app's copy is current
      return { img: tank.img, fish: tank.fish || [], name: tank.name, t: tank.t };
    }
    case "gift_send": {
      const kind = req.kind === "egg" ? "egg" : "feed";
      if (!(await areFriends(me, req.id))) return { err: "not_friends" };
      let ok = false;
      await updP(me, "sent", (v) => { const s = v || {}; const k = req.id + "_" + kind; if (s[k] === day) return undefined; s[k] = day; ok = true;
        for (const key of Object.keys(s)) if (s[key] < day - 2) delete s[key]; return s; });
      if (!ok) return { err: "already" };
      const prof = await myProfile();
      await updP(req.id, "inbox", (v) => (v || []).concat([{ k: kind, from: prof ? prof.name : "A FRIEND", t: now }]).slice(-MAX_INBOX));
      return { ok: true };
    }
    case "gift_collect": {
      let got = [];
      await updP(me, "inbox", (v) => { got = v || []; return got.length ? [] : undefined; });
      return { gifts: got };
    }
  }
  return { err: "bad" };
};

module.exports.params = { req: { type: "String", required: true } };
