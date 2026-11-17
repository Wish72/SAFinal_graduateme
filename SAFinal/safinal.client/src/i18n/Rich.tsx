import { Fragment, type ReactNode } from 'react';
import { t, type MsgKey } from './index';

/** 含元件的句子：文字裡的 {name} 換成 parts 裡的 React 節點（例如粗體數字）。 */
export default function Rich({ k, parts }: { k: MsgKey; parts: Record<string, ReactNode> }) {
    const out = t(k).split(/(\{\w+\})/g).map((seg, i) => {
        const m = /^\{(\w+)\}$/.exec(seg);
        return <Fragment key={i}>{m && m[1] in parts ? parts[m[1]] : seg}</Fragment>;
    });
    return <>{out}</>;
}
