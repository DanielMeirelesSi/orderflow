import { useEffect, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import type { Product } from '../products/api';
import { CommandFailure, execute, getHistory, getStock } from './api';
import type { Command, Movement, Page, Reservation, Stock } from './api';
import { forget, remember, restore } from './pending';

interface Snapshot {
  stock: Stock;
  reservations: Page<Reservation>;
  movements: Page<Movement>;
}

export default function InventoryPanel({
  product,
  onClose,
}: {
  product: Product;
  onClose: () => void;
}) {
  const [initial] = useState(() => restore(product.id));
  const [saved, setSaved] = useState<Command | null>(initial.command);
  const [storageError, setStorageError] = useState(initial.error);
  const [data, setData] = useState<Snapshot | null>(null);
  const [reservationPage, setReservationPage] = useState(1);
  const [movementPage, setMovementPage] = useState(1);
  const [revision, setRevision] = useState(0);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState('');
  const [operationError, setOperationError] = useState('');
  const [notice, setNotice] = useState('');
  const [busy, setBusy] = useState(false);
  const inFlight = useRef(false);

  useEffect(() => {
    const controller = new AbortController();
    Promise.all([
      getStock(product.id, controller.signal),
      getHistory<Reservation>(
        product.id,
        'reservations',
        reservationPage,
        controller.signal,
      ),
      getHistory<Movement>(
        product.id,
        'movements',
        movementPage,
        controller.signal,
      ),
    ])
      .then(([stock, reservations, movements]) => {
        if (!controller.signal.aborted) {
          setData({ stock, reservations, movements });
          setLoadError('');
        }
      })
      .catch(() => {
        if (!controller.signal.aborted)
          setLoadError('Unable to load inventory. Refresh and try again.');
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [product.id, reservationPage, movementPage, revision]);

  function refresh(resetPages = false) {
    setLoading(true);
    setLoadError('');
    if (resetPages) {
      setReservationPage(1);
      setMovementPage(1);
    }
    setRevision((value) => value + 1);
  }

  function clearSaved(expectedKey?: string) {
    forget(product.id, expectedKey);
    const latest = restore(product.id);
    setSaved(latest.command);
    setStorageError(latest.error);
    if (latest.error)
      throw new Error('Saved retry information is unavailable.');
  }

  async function perform(command: Command) {
    if (inFlight.current) return;
    inFlight.current = true;
    setBusy(true);
    setNotice('');
    setOperationError('');
    let sent = false;
    try {
      remember(command);
      setSaved(command);
      sent = true;
      await execute(command);
      try {
        clearSaved(command.key);
      } catch {
        setStorageError(
          'The operation completed, but saved retry information could not be cleared. Review history and retry the saved operation safely.',
        );
      }
      setNotice(
        command.kind === 'receipt'
          ? 'Stock received.'
          : command.kind === 'reserve'
            ? 'Reservation created.'
            : command.kind === 'confirm'
              ? 'Reservation confirmed.'
              : 'Reservation cancelled.',
      );
      refresh(true);
    } catch (error) {
      if (!sent)
        setStorageError(
          'Unable to preserve retry information in this browser. No new operation was sent. Check session storage and retry.',
        );
      else if (error instanceof CommandFailure && error.definitive) {
        try {
          clearSaved(command.key);
        } catch {
          setStorageError('Saved retry information could not be cleared.');
        }
        setOperationError(error.message);
        refresh();
      } else
        setOperationError(
          'The operation outcome is uncertain. Retry the saved operation; it may already have completed.',
        );
    } finally {
      inFlight.current = false;
      setBusy(false);
    }
  }

  function submit(
    event: FormEvent<HTMLFormElement>,
    kind: 'receipt' | 'reserve',
  ) {
    event.preventDefault();
    if (saved || storageError || inFlight.current) return;
    const quantity = Number(new FormData(event.currentTarget).get('quantity'));
    if (!Number.isInteger(quantity) || quantity < 1 || quantity > 2147483647) {
      setOperationError('Quantity must be a positive 32-bit integer.');
      return;
    }
    void perform({
      kind,
      productId: product.id,
      quantity,
      key: crypto.randomUUID(),
    });
  }

  function transition(reservation: Reservation, kind: 'confirm' | 'cancel') {
    if (saved || storageError || inFlight.current) return;
    void perform({
      kind,
      productId: product.id,
      reservationId: reservation.id,
      key: crypto.randomUUID(),
    });
  }

  const disabled =
    busy ||
    saved !== null ||
    Boolean(storageError) ||
    loading ||
    Boolean(loadError);
  return (
    <section className="panel inventory-panel" aria-label="Inventory">
      <div className="section-heading">
        <div>
          <p className="eyebrow">INVENTORY / STOCK &amp; RESERVATIONS</p>
          <h2>Inventory — {product.sku}</h2>
          <p>{product.name}</p>
        </div>
        <div className="inventory-actions">
          <button onClick={() => refresh()}>Refresh inventory</button>
          <button onClick={onClose}>Close inventory</button>
        </div>
      </div>
      <div className="inventory-content">
        {loading && <p role="status">Loading inventory…</p>}
        {loadError && (
          <p className="error" role="alert">
            {loadError}
          </p>
        )}
        {operationError && (
          <p className="error" role="alert">
            {operationError}
          </p>
        )}
        {notice && (
          <p className="notice" role="status">
            {notice}
          </p>
        )}
        {storageError && (
          <div className="error" role="alert">
            <p>{storageError}</p>
            {!saved && (
              <button
                onClick={() => {
                  try {
                    clearSaved();
                    setStorageError('');
                  } catch {
                    setStorageError(
                      'Session storage is unavailable. No operation was sent.',
                    );
                  }
                }}
              >
                Discard unreadable retry data
              </button>
            )}
          </div>
        )}
        {saved && !busy && (
          <div className="retry-operation">
            <p>
              {saved.kind === 'receipt'
                ? `Pending stock receipt: ${saved.quantity} units.`
                : saved.kind === 'reserve'
                  ? `Pending reservation: ${saved.quantity} units.`
                  : `${saved.kind === 'confirm' ? 'Pending confirmation' : 'Pending cancellation'}: reservation ${saved.reservationId}.`}
            </p>
            <p>
              An operation is unresolved. Retrying uses the original details and
              cannot duplicate its effects.
            </p>
            <button
              onClick={() => {
                void perform(saved);
              }}
            >
              Retry saved operation
            </button>
          </div>
        )}
        {!loadError && data && (
          <>
            <div className="stock-summary" aria-label="Stock balance">
              <p>Physical: {data.stock.physical}</p>
              <p>Reserved: {data.stock.reserved}</p>
              <p>Available: {data.stock.available}</p>
            </div>
            <div className="inventory-forms">
              <form onSubmit={(event) => submit(event, 'receipt')}>
                <fieldset disabled={disabled}>
                  <label htmlFor="receive-quantity">Receive quantity</label>
                  <input
                    id="receive-quantity"
                    name="quantity"
                    type="number"
                    min="1"
                    max="2147483647"
                    step="1"
                    required
                    defaultValue="1"
                  />
                  <button type="submit" className="primary">
                    Receive stock
                  </button>
                </fieldset>
              </form>
              <form onSubmit={(event) => submit(event, 'reserve')}>
                <fieldset disabled={disabled}>
                  <label htmlFor="reserve-quantity">Reserve quantity</label>
                  <input
                    id="reserve-quantity"
                    name="quantity"
                    type="number"
                    min="1"
                    max="2147483647"
                    step="1"
                    required
                    defaultValue="1"
                  />
                  <button type="submit" className="primary">
                    Reserve units
                  </button>
                </fieldset>
              </form>
            </div>
            <h3>Reservations</h3>
            {data.reservations.items.length === 0 ? (
              <p>No reservations.</p>
            ) : (
              <div className="table-scroll">
                <table>
                  <caption className="sr-only">Product reservations</caption>
                  <thead>
                    <tr>
                      <th>Reservation</th>
                      <th>Units</th>
                      <th>State</th>
                      <th>Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.reservations.items.map((reservation) => (
                      <tr key={reservation.id}>
                        <td>
                          <code>{reservation.id}</code>
                        </td>
                        <td>{reservation.quantity}</td>
                        <td>{reservation.status}</td>
                        <td>
                          {reservation.status === 'active' && (
                            <div className="inventory-actions">
                              <button
                                disabled={disabled}
                                aria-label={`Confirm reservation ${reservation.id}`}
                                onClick={() =>
                                  transition(reservation, 'confirm')
                                }
                              >
                                Confirm
                              </button>
                              <button
                                disabled={disabled}
                                aria-label={`Cancel reservation ${reservation.id}`}
                                onClick={() =>
                                  transition(reservation, 'cancel')
                                }
                              >
                                Cancel
                              </button>
                            </div>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
            <Pages
              label="Reservation pages"
              page={reservationPage}
              total={data.reservations.totalCount}
              disabled={busy}
              change={(page) => {
                setLoading(true);
                setReservationPage(page);
              }}
            />
            <h3>Movement history</h3>
            {data.movements.items.length === 0 ? (
              <p>No movements.</p>
            ) : (
              <div className="table-scroll">
                <table>
                  <caption className="sr-only">Product stock movements</caption>
                  <thead>
                    <tr>
                      <th>When</th>
                      <th>Movement</th>
                      <th>Units</th>
                      <th>Physical change</th>
                      <th>Reserved change</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.movements.items.map((movement) => (
                      <tr key={movement.id}>
                        <td>
                          <time dateTime={movement.createdAt}>
                            {new Date(movement.createdAt).toLocaleString()}
                          </time>
                        </td>
                        <td>{movement.kind}</td>
                        <td>{movement.quantity}</td>
                        <td>{movement.physicalDelta}</td>
                        <td>{movement.reservedDelta}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
            <Pages
              label="Movement pages"
              page={movementPage}
              total={data.movements.totalCount}
              disabled={busy}
              change={(page) => {
                setLoading(true);
                setMovementPage(page);
              }}
            />
          </>
        )}
      </div>
    </section>
  );
}

function Pages({
  label,
  page,
  total,
  disabled,
  change,
}: {
  label: string;
  page: number;
  total: number;
  disabled: boolean;
  change: (page: number) => void;
}) {
  return (
    <nav className="pagination" aria-label={label}>
      <span>Page {page}</span>
      <div>
        <button
          disabled={disabled || page === 1}
          onClick={() => change(page - 1)}
        >
          Previous
        </button>
        <button
          disabled={disabled || page * 20 >= total}
          onClick={() => change(page + 1)}
        >
          Next
        </button>
      </div>
    </nav>
  );
}
