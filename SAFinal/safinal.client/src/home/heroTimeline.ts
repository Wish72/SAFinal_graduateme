import { createTimeline } from './timeline';
import {
    ANSWER,
    BARS,
    BLOCKS,
    BLOCK_NEW,
    BLOCK_REPLACED,
    CREDIT_PULSES,
    LOOP,
    RING,
    RING_C,
    RING_GOAL,
    SQ_N,
    TYPING,
    blockRect,
    sqPos,
    typingCenter,
    userCenter,
} from './heroGeo';

/*
 * 首屏三幕時間軸（毫秒，總長 16000，無縫循環）
 *   第一幕 學分  0 – 5600   方塊落下堆疊 → 收束成圓環、數字 0 → 86、三條橫條長出
 *   第二幕 排課  5600 – 10100  圓環縮成徽章、格線畫出週課表、色塊滑入、新色塊置換舊色塊
 *   第三幕 諮詢  10100 – 16000  色塊收合成泡泡、打字中 → 展開回答、條號標籤 → 收成一個點 → 變回第一個方塊
 * 每個元素一條軌道（keyframes），以 data-t 屬性定位。
 */
export function buildHero(root: HTMLElement): Animation[] {
    return createTimeline(root, LOOP, (T) => {
        /* ---------- 第一幕 ---------- */
        for (let i = 0; i < SQ_N; i++) {
            const p = sqPos(i);
            const dx = RING.cx - p.cx;
            const dy = RING.cy - p.cy;
            if (i === 0) {
                // 第一個方塊從上一輪的小圓點接過來，一開始就在原位
                T('[data-t="sq0"]')
                    .move(2100, 2600, { x: dx, y: dy, s: 0.1, o: 0 })
                    .set(15690, { x: 0, y: 0, s: 1 })
                    .move(15700, 16000, { o: 1 });
            } else {
                const s = 100 + (i - 1) * 70;
                T(`[data-t="sq${i}"]`, { y: -260, o: 0 })
                    .set(s, { o: 1 })
                    .move(s, s + 420, { y: 0 }, 'out')
                    .move(2100, 2600, { x: dx, y: dy, s: 0.1, o: 0 });
            }
        }

        T('[data-t="ring"]', { s: 0.5, o: 0 })
            .move(2300, 2800, { s: 1, o: 1 }, 'out')
            .move(5600, 6100, { x: -124, y: -154, s: 0.28 })
            .move(10100, 10500, { o: 0 });
        T('[data-t="rp"]', { d: RING_C }).move(2700, 4100, { d: RING_C * (1 - RING_GOAL) }, 'out');
        T('[data-t="den"]', { o: 0 }).move(2800, 3100, { o: 1 }, 'out').move(5400, 5600, { o: 0 });

        BARS.forEach((_, i) => {
            T(`[data-t="bar${i}"]`, { x: 30, o: 0 })
                .move(2900 + i * 150, 3350 + i * 150, { x: 0, o: 1 }, 'out')
                .move(5700 + i * 60, 6050 + i * 60, { x: 40, o: 0 });
        });
        T('[data-t="bf0"]', { sx: 0 }).from('0% 50%').move(3100, 3700, { sx: 1 }, 'out');
        T('[data-t="bf1"]', { sx: 0 }).from('0% 50%').move(3250, 3850, { sx: 1 }, 'out');
        T('[data-t="bf2"]', { sx: 0 }).from('0% 50%').move(3400, 3800, { sx: 1 }, 'out');
        T('[data-t="bh"]', { sx: 0 }).from('0% 50%').move(3800, 4200, { sx: 1 }, 'out');
        T('[data-t="bq"]', { o: 0 }).move(4000, 4300, { o: 1 }, 'out');

        /* ---------- 第二幕 ---------- */
        T('[data-t="grid"]', { o: 0 }).set(5800, { o: 1 }).move(10100, 10500, { o: 0 });
        for (let j = 0; j < 11; j++) {
            T(`[data-t="gl${j}"]`, { d: 1 })
                .move(5800 + j * 40, 6250 + j * 40, { d: 0 }, 'out')
                .set(10600, { d: 1 });
        }
        for (let c = 0; c < 5; c++) {
            T(`[data-t="gh${c}"]`, { o: 0, y: 6 })
                .move(6100 + c * 50, 6400 + c * 50, { o: 1, y: 0 }, 'out')
                .set(10600, { o: 0, y: 6 });
        }

        BLOCKS.forEach((b, i) => {
            const s = 6350 + i * 90;
            const r = blockRect(b);
            const tr = T(`[data-t="blk${i}"]`, { x: b.side * 320, o: 0 })
                .set(s, { o: 1 })
                .move(s, s + 480, { x: 0 }, 'out');
            if (i === BLOCK_REPLACED) {
                tr.move(8500, 8950, { x: 140, o: 0 });
            } else {
                tr.move(10100, 10700, { x: typingCenter.x - r.cx, y: typingCenter.y - r.cy, s: 0.15, o: 0 });
            }
        });
        const rn = blockRect(BLOCK_NEW);
        T('[data-t="blkN"]', { y: -150, o: 0 })
            .set(8100, { o: 1 })
            .move(8100, 8550, { y: 0 }, 'out')
            .move(10100, 10700, { x: typingCenter.x - rn.cx, y: typingCenter.y - rn.cy, s: 0.15, o: 0 });
        T('[data-t="rip"]', { s: 0.5, o: 0 })
            .set(8550, { o: 0.9 })
            .move(8550, 9050, { s: 1.5, o: 0 }, 'out');

        T('[data-t="pill"]', { y: -14, o: 0 })
            .move(5900, 6300, { y: 0, o: 1 }, 'out')
            .move(10100, 10500, { y: -14, o: 0 });
        const pulse = T('[data-t="pulse"]', { s: 1 });
        for (const p of CREDIT_PULSES) pulse.move(p, p + 100, { s: 1.18 }, 'out').move(p + 100, p + 250, { s: 1 });

        /* ---------- 第三幕 ---------- */
        T('[data-t="tb"]', { s: 0.15, o: 0 })
            .move(10350, 10750, { s: 1, o: 1 }, 'out')
            .move(12300, 12800, {
                sx: ANSWER.w / TYPING.w,
                sy: ANSWER.h / TYPING.h,
                x: ANSWER.x + ANSWER.w / 2 - typingCenter.x,
                y: ANSWER.y + ANSWER.h / 2 - typingCenter.y,
                o: 0,
            });
        for (let k = 0; k < 3; k++) {
            const tr = T(`[data-t="dot${k}"]`, { o: 0.25 });
            for (let n = 0; n < 3; n++) {
                const t0 = 10850 + n * 400 + k * 110;
                tr.move(t0, t0 + 160, { o: 1 }, 'out').move(t0 + 160, t0 + 380, { o: 0.25 });
            }
            tr.move(12250, 12400, { o: 0 });
        }

        const ax = ANSWER.x + ANSWER.w / 2;
        const ay = ANSWER.y + ANSWER.h / 2;
        const dot = sqPos(0);
        T('[data-t="ub"]', { x: 50, o: 0 })
            .move(10900, 11300, { x: 0, o: 1 }, 'out')
            .move(15100, 15700, { x: dot.cx - userCenter.x, y: dot.cy - userCenter.y, s: 0.06, o: 0 });
        T('[data-t="ab"]', {
            sx: TYPING.w / ANSWER.w,
            sy: TYPING.h / ANSWER.h,
            x: typingCenter.x - ax,
            y: typingCenter.y - ay,
            o: 0,
        })
            .move(12300, 12800, { sx: 1, sy: 1, x: 0, y: 0, o: 1 }, 'out')
            .move(15100, 15700, { x: dot.cx - ax, y: dot.cy - ay, s: 0.05, o: 0 });
        for (let k = 0; k < 4; k++) {
            T(`[data-t="al${k}"]`, { sx: 0 })
                .from('0% 50%')
                .move(12650 + k * 70, 13050 + k * 70, { sx: 1 }, 'out')
                .move(15000, 15300, { o: 0 });
        }
        T('[data-t="tg"]', { y: -24, o: 0 })
            .move(13100, 13600, { y: 0, o: 1 }, 'out')
            .move(15000, 15400, { y: -30, o: 0 });
        T('[data-t="dt"]', { s: 0.2, o: 0 })
            .move(15500, 15700, { s: 1, o: 1 }, 'out')
            .move(15700, 16000, { o: 0 });
    });
}

