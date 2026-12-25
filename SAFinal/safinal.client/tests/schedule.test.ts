import { test } from 'node:test';
import assert from 'node:assert/strict';
import { insertForPlacement, movePreference, resolvePreferences } from '../src/timetable/schedule.ts';
import type { Course, Slot } from '../src/timetable/types.ts';

const slot = (day: number, start: number, end: number): Slot => ({ day, start, end, startTime: '', endTime: '' });
function course(id: string, slots: Slot[], opts: Partial<Course> = {}): Course {
    return {
        id, code: id, name: id, nameEn: '', teacher: '', credits: 2, year: 1, group: '', deptId: '', dept: '',
        type: '系定選修', lang: '', note: '', enrolled: null, capacity: null, timeText: '', slots, ...opts,
    };
}
const ids = (cs: Course[]) => cs.map(c => c.id);

const A = course('A', [slot(1, 3, 4)]);
const B = course('B', [slot(1, 4, 5)]);
const C = course('C', [slot(1, 5, 6)]);
const A2 = course('A2', [slot(2, 1, 2)], { code: 'A' });

test('衝堂的後面志願落選', () => {
    const r = resolvePreferences([A, B]);
    assert.deepEqual(ids(r.accepted), ['A']);
    assert.deepEqual(r.entries[1].reason, { kind: 'clash', by: 1 });
});

test('同科目另一班：拖入後原班落選', () => {
    const prefs = insertForPlacement([A], A2);
    assert.deepEqual(ids(prefs), ['A2', 'A']);
    const r = resolvePreferences(prefs);
    assert.deepEqual(ids(r.accepted), ['A2']);
    assert.deepEqual(r.entries[1].reason, { kind: 'same', by: 1 });
});

test('落選的課不擋後面的志願', () => {
    assert.deepEqual(ids(resolvePreferences([A, B, C]).accepted), ['A', 'C']);
});

test('衝堂取代：拖入 B 變成 B、A', () => {
    const prefs = insertForPlacement([A], B);
    assert.deepEqual(ids(prefs), ['B', 'A']);
    assert.deepEqual(ids(resolvePreferences(prefs).accepted), ['B']);
});

test('插在最前面的衝突課之前', () => {
    const a = course('a', [slot(1, 1, 2)]);
    const b = course('b', [slot(1, 3, 4)]);
    const c = course('c', [slot(2, 3, 4)]);
    const d = course('d', [slot(1, 4, 4), slot(2, 4, 4)]);
    const prefs = insertForPlacement([a, b, c], d);
    assert.deepEqual(ids(prefs), ['a', 'd', 'b', 'c']);
    const r = resolvePreferences(prefs);
    assert.deepEqual(ids(r.accepted), ['a', 'd']);
    assert.deepEqual(r.entries[2].reason, { kind: 'clash', by: 2 });
    assert.deepEqual(r.entries[3].reason, { kind: 'clash', by: 2 });
});

test('沒有衝突就接在最後', () => {
    const E = course('E', [slot(3, 1, 2)]);
    assert.deepEqual(ids(insertForPlacement([A], E)), ['A', 'E']);
});

test('把落選的課拉回來', () => {
    assert.deepEqual(ids(insertForPlacement([B, A], A)), ['A', 'B']);
});

test('往前調後面的志願', () => {
    const prefs = movePreference([A, B], 1, 0);
    const r = resolvePreferences(prefs);
    assert.deepEqual(ids(r.accepted), ['B']);
    assert.deepEqual(r.entries[1].reason, { kind: 'clash', by: 1 });
});

test('25 學分線與超過上限仍排入', () => {
    const list = Array.from({ length: 8 }, (_, i) => course(`x${i}`, [slot(i % 5 + 1, Math.floor(i / 5) * 3 + 1, Math.floor(i / 5) * 3 + 2)], { credits: 3 }));
    const r = resolvePreferences([...list, course('y', [], { credits: 3 })]);
    assert.equal(r.credits, 27);
    assert.equal(r.capLineBefore, 9);
    assert.equal(r.entries[8].status, 'in');
    assert.equal(r.entries[8].overCap, true);
    assert.equal(r.entries[7].overCap, false);
});

test('落選的課不計學分、無固定時間不衝突', () => {
    const P = course('P', [], { credits: 3 });
    const r = resolvePreferences([A, B, P]);
    assert.equal(r.credits, 5);
    assert.deepEqual(ids(r.accepted), ['A', 'P']);
});

test('舊版陣列（無衝突）推導結果與原課表相同', () => {
    const old = [A, C, course('Z', [slot(4, 1, 2)])];
    assert.deepEqual(ids(resolvePreferences(old).accepted), ids(old));
});

// ---------- 通識每學期上限（BR-07⑦、T-26） ----------
import { makeGeTagger, normalizeCourseName, ruleSetForYear, type GeContext } from '../src/timetable/schedule.ts';
import type { GeneralEdData, GeRuleSet } from '../src/timetable/types.ts';

const ART = '藝術與人文思維', CIV = '公民與社會探究';
const ge = (id: string, day: number, opts: Partial<Course> = {}) => course(id, [slot(day, 1, 2)], { deptId: 'G000', credits: 3, ...opts });
const domains: GeRuleSet['domains'] = [
    { group: 'core', name: ART }, { group: 'core', name: CIV },
    { group: 'diverse', name: '人文藝術' }, { group: 'diverse', name: '社會科學' },
];
const old: GeRuleSet = {
    key: 'ge-112', name: '', admissionYearFrom: null, admissionYearTo: 113, domains, courses: [],
    perTermLimits: { coreMaxCourses: 1, diverseMaxCredits: 8, basis: '' },
};
const neu: GeRuleSet = {
    key: 'ge-114', name: '', admissionYearFrom: 114, admissionYearTo: null, domains,
    courses: [{ name: '臺灣史（全英語）', group: 'core', domain: ART }],
    perTermLimits: { coreMaxCourses: 2, diverseMaxCredits: 8, basis: '' },
};
const data: GeneralEdData = {
    termId: 74, source: null, fetchedAt: null, ruleSets: [old, neu],
    sections: {
        K1: { group: 'core', domain: ART }, K2: { group: 'core', domain: ART }, K3: { group: 'core', domain: CIV },
        D1: { group: 'diverse', domain: '人文藝術' }, D2: { group: 'diverse', domain: '人文藝術' },
        D3: { group: 'diverse', domain: '社會科學' }, D4: { group: 'diverse', domain: '社會科學' },
    },
};
const ctx = (rs: GeRuleSet): GeContext => ({ tagOf: makeGeTagger(data, rs, 74), limits: rs.perTermLimits });
const K1 = ge('K1', 1), K2 = ge('K2', 2), K3 = ge('K3', 3);

test('T-26① 114 入學核心超過 2 門，第 3 門候補', () => {
    const r = resolvePreferences([K1, K2, K3], ctx(neu));
    assert.deepEqual(ids(r.accepted), ['K1', 'K2']);
    assert.deepEqual(r.entries[2].reason, { kind: 'core', by: [1, 2], max: 2 });
});

test('T-26② 113 入學核心兩領域合計 1 門：不同領域的第 2 門也候補', () => {
    const r = resolvePreferences([K1, K3], ctx(old));   // K1 藝術與人文思維、K3 公民與社會探究
    assert.deepEqual(ids(r.accepted), ['K1']);
    assert.deepEqual(r.entries[1].reason, { kind: 'core', by: [1], max: 1 });
});

test('T-26③ 多元超過 8 學分', () => {
    const D1 = ge('D1', 1, { credits: 3 }), D2 = ge('D2', 2, { credits: 3 }), D3 = ge('D3', 3, { credits: 2 }), D4 = ge('D4', 4, { credits: 2 });
    const r = resolvePreferences([D1, D2, D3, D4], ctx(neu));
    assert.deepEqual(ids(r.accepted), ['D1', 'D2', 'D3']);
    assert.deepEqual(r.entries[3].reason, { kind: 'diverse', by: [1, 2, 3], max: 8, credits: 8 });
});

test('候補不占名額：衝堂的核心課不算進 2 門', () => {
    const Kx = ge('K2', 1);   // 與 K1 同時段
    const r = resolvePreferences([K1, Kx, K3], ctx(neu));
    assert.deepEqual(ids(r.accepted), ['K1', 'K3']);
    assert.equal(r.entries[1].reason?.kind, 'clash');
});

test('領域待確認與非通識課不計上限', () => {
    const tag = makeGeTagger(data, neu, 74);
    assert.deepEqual(tag(ge('X', 1, { name: '全新的通識課' })), { group: 'unknown' });
    assert.equal(tag(course('Y', [], { deptId: 'C510' })), null);
    assert.deepEqual(tag(ge('Z', 1, { name: '臺灣史(全英語)' })), { group: 'core', domain: ART });   // 課名比對：全半形括號視為相同
    const U = [4, 5, 6].map(d => ge(`U${d}`, d, { name: `新課${d}` }));
    assert.equal(resolvePreferences([K1, K3, ...U], ctx(neu)).accepted.length, 5);
});

test('英文專修學習不屬核心或多元，批判性思考仍是領域待確認', () => {
    const rs: GeRuleSet = { ...neu, perTermLimits: { ...neu.perTermLimits, nonCoreDiverse: ['英文專修學習'] } };
    const tag = makeGeTagger(data, rs, 74);
    assert.equal(tag(ge('H1', 4, { name: '英文專修學習(2)' })), null);
    assert.equal(tag(ge('H2', 5, { name: '英文專修學習（6）' })), null);
    assert.deepEqual(tag(ge('H3', 6, { name: '批判性思考：閱讀與思辨' })), { group: 'unknown' });
    assert.equal(tag(course('H4', [], { deptId: 'C510', name: '英文專修學習(2)' })), null);
});

test('學期不同時不採用開課序號對照', () => {
    assert.deepEqual(makeGeTagger(data, neu, 72)(K1), { group: 'unknown' });
});

test('拖進課表：超過核心上限時插在占用名額的志願之前', () => {
    const prefs = insertForPlacement([K1, K2], K3, ctx(neu));
    assert.deepEqual(ids(prefs), ['K1', 'K3', 'K2']);
    assert.equal(resolvePreferences(prefs, ctx(neu)).entries[2].reason?.kind, 'core');
});

test('依入學學年度選架構、課名正規化', () => {
    assert.equal(ruleSetForYear([old, neu], 113)?.key, 'ge-112');
    assert.equal(ruleSetForYear([old, neu], 114)?.key, 'ge-114');
    assert.equal(normalizeCourseName('寓言－經典與多元思維'), normalizeCourseName('寓言-經典與多元思維'));
});
