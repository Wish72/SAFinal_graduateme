/*
 * 極小的時間軸引擎：用 Web Animations API 把「關鍵時間點」寫成 keyframes。
 * 只動 transform（位移／縮放）、opacity、stroke-dashoffset。
 * 同一個舞台的所有軌道用同一個 duration、同樣 infinite，所以可以整批暫停／跳到指定時間。
 */

export interface Props {
    x?: number;
    y?: number;
    /** 等比縮放 */
    s?: number;
    sx?: number;
    sy?: number;
    /** opacity */
    o?: number;
    /** stroke-dashoffset */
    d?: number;
}

type Ease = 'io' | 'out' | 'lin';
type Key = 'x' | 'y' | 'sx' | 'sy' | 'o' | 'd';
type State = Record<Key, number>;
interface Stop {
    t: number;
    s: State;
    e: Ease;
}

function norm(p: Props): Partial<State> {
    const r: Partial<State> = {};
    if (p.x !== undefined) r.x = p.x;
    if (p.y !== undefined) r.y = p.y;
    if (p.s !== undefined) {
        r.sx = p.s;
        r.sy = p.s;
    }
    if (p.sx !== undefined) r.sx = p.sx;
    if (p.sy !== undefined) r.sy = p.sy;
    if (p.o !== undefined) r.o = p.o;
    if (p.d !== undefined) r.d = p.d;
    return r;
}

const r3 = (n: number) => Math.round(n * 1000) / 1000;

export class Track {
    origin = 'center';
    private used = new Set<Key>();
    private cur: State;
    private stops: Stop[];

    constructor(init: Props = {}) {
        const n = norm(init);
        this.cur = { x: 0, y: 0, sx: 1, sy: 1, o: 1, d: 0, ...n };
        (Object.keys(n) as Key[]).forEach((k) => this.used.add(k));
        this.stops = [{ t: 0, s: { ...this.cur }, e: 'io' }];
    }

    /** 縮放的原點，例如 '0% 50%' 讓橫條從左邊長出來。 */
    from(origin: string) {
        this.origin = origin;
        return this;
    }

    /** 從 t0 到 t1 把狀態變成 p；t0 之前保持原狀。時間必須由小到大。 */
    move(t0: number, t1: number, p: Props, e: Ease = 'io') {
        const last = this.stops[this.stops.length - 1];
        if (t0 < last.t) throw new Error(`timeline: ${t0} comes before ${last.t}`);
        if (last.t < t0) this.stops.push({ t: t0, s: { ...this.cur }, e });
        else last.e = e;
        const n = norm(p);
        (Object.keys(n) as Key[]).forEach((k) => this.used.add(k));
        this.cur = { ...this.cur, ...n };
        this.stops.push({ t: t1, s: { ...this.cur }, e: 'io' });
        return this;
    }

    /** 在 t 瞬間切換（只用在元素看不見的時候，例如重置）。 */
    set(t: number, p: Props) {
        return this.move(t - 1, t, p, 'lin');
    }

    keyframes(loop: number, eases: Record<Ease, string>): Keyframe[] {
        const stops = [...this.stops];
        const last = stops[stops.length - 1];
        if (last.t < loop) stops.push({ t: loop, s: { ...last.s }, e: last.e });
        const hasT = ['x', 'y', 'sx', 'sy'].some((k) => this.used.has(k as Key));
        return stops.map((st) => {
            const kf: Keyframe = { offset: Math.min(1, st.t / loop), easing: eases[st.e] };
            if (hasT) kf.transform = `translate(${r3(st.s.x)}px, ${r3(st.s.y)}px) scale(${r3(st.s.sx)}, ${r3(st.s.sy)})`;
            if (this.used.has('o')) kf.opacity = r3(st.s.o);
            if (this.used.has('d')) kf.strokeDashoffset = String(r3(st.s.d));
            return kf;
        });
    }
}

type Target = string | Element | null;
export type TrackFactory = (target: Target, init?: Props) => Track;

/** 在 root 之下建立所有軌道，回傳 Animation 陣列（全部同步、無限循環）。 */
export function createTimeline(root: Element, loop: number, define: (track: TrackFactory) => void): Animation[] {
    const cs = getComputedStyle(root);
    const tok = (name: string, fallback: string) => cs.getPropertyValue(name).trim() || fallback;
    const eases: Record<Ease, string> = {
        io: tok('--ease-in-out', 'cubic-bezier(0.65, 0, 0.35, 1)'),
        out: tok('--ease-out', 'cubic-bezier(0.22, 1, 0.36, 1)'),
        lin: 'linear',
    };
    const bound: Array<[Element, Track]> = [];
    const factory: TrackFactory = (target, init) => {
        const el = typeof target === 'string' ? root.querySelector(target) : target;
        const tr = new Track(init);
        if (el) bound.push([el, tr]);
        return tr;
    };
    define(factory);
    return bound.map(([el, tr]) => {
        const style = (el as SVGElement | HTMLElement).style;
        style.transformBox = 'fill-box';
        style.transformOrigin = tr.origin;
        return el.animate(tr.keyframes(loop, eases), { duration: loop, iterations: Infinity, easing: 'linear' });
    });
}
