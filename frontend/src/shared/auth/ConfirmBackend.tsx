/*
 * Asks before a link connects the dashboard to a backend the user has never signed in to.
 *
 * Shown instead of the app, so nothing is requested from that backend, and nothing can be sent to
 * it, until the user has seen its whole address and chosen it.
 */
export default function ConfirmBackend(
  props: Readonly<{ url: string; onConnect: () => void; onCancel: () => void }>,
) {
  return (
    <div className="login-wrapper">
      <div className="login-card">
        <h1>magic</h1>
        <p style={{ margin: 0 }}>The link you opened wants to connect you to this backend:</p>
        {/* The origin alone, since a user name or a path can be made to look like another host. */}
        <strong style={{ overflowWrap: 'anywhere' }}>{new URL(props.url).origin}</strong>
        <p className="muted" style={{ margin: 0 }}>
          You have not signed in to it before. Whatever you sign in with is sent to this address, so
          only connect if you recognise it.
        </p>
        <button type="button" className="btn btn-secondary" onClick={props.onCancel}>
          Cancel
        </button>
        <button type="button" className="btn" onClick={props.onConnect}>
          Connect
        </button>
      </div>
    </div>
  );
}
