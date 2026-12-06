import { showToast } from '@shared/lib/toast';
import { useState } from 'react';

import { httpPin } from '../../lib/slots';

/*
 * Wizard granting outbound HTTP. Every http verb is pin-required on the backend - a
 * [whitelist] refuses to grant one without a URL pin - so a URL is required, and pins
 * every granted verb to that address: scheme, host and port must match exactly, while
 * the path matches anything at or below it.
 */
export default function HttpAccessWizard(
  props: Readonly<{ onAdd: (lines: string[]) => void; onCancel: () => void }>,
) {
  const [verbs, setVerbs] = useState<Record<string, boolean>>({
    get: true,
    post: false,
    put: false,
    patch: false,
    delete: false,
  });
  const [url, setUrl] = useState('');

  function toggle(verb: string, on: boolean) {
    setVerbs({ ...verbs, [verb]: on });
  }

  function add() {
    if (!url.trim()) {
      showToast('A URL is required — the backend refuses unpinned HTTP verbs', true);
      return;
    }
    const lines = Object.keys(verbs)
      .filter(verb => verbs[verb])
      .map(verb => 'http.' + verb + ':' + httpPin(url));
    if (lines.length === 0) {
      showToast('Tick at least one verb', true);
      return;
    }
    props.onAdd(lines);
  }

  return (
    <div className="card" style={{ padding: 10, marginBottom: 6 }}>
      <div className="toolbar" style={{ marginBottom: 6 }}>
        <div style={{ fontWeight: 600, fontSize: 13 }}>Outbound HTTP</div>
        {['get', 'post', 'put', 'patch', 'delete'].map(verb => (
          <label key={verb} style={{ display: 'flex', alignItems: 'center', gap: 4 }}>
            <input
              type="checkbox"
              checked={verbs[verb]}
              onChange={e => toggle(verb, e.target.checked)}
            />
            {verb.toUpperCase()}
          </label>
        ))}
        <span className="spacer" />
        <button className="btn btn-small" onClick={add}>
          Add
        </button>
        <button className="btn btn-secondary btn-small" onClick={props.onCancel}>
          Close
        </button>
      </div>
      <div className="toolbar">
        <label
          style={{ display: 'flex', alignItems: 'center', gap: 6, flex: 1 }}
          title="Scheme, host and port must match exactly; the path matches anything at or below this address"
        >
          URL{' '}
          <input
            type="text"
            placeholder="https://api.example.com/"
            value={url}
            onChange={e => setUrl(e.target.value)}
            style={{ flex: 1 }}
          />
        </label>
      </div>
      <span className="muted" style={{ fontSize: 12 }}>
        A granted verb is pinned to this address: scheme, host and port must match exactly, and the
        path matches anything at or below it. {'{placeholder}'} segments mark variable parts of the
        path. Edit the list below for a different pin per verb, since the backend refuses an HTTP
        verb without one.
      </span>
    </div>
  );
}
