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
