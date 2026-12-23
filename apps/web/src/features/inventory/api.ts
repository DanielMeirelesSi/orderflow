export interface Stock {
  productId: string;
  physical: number;
  reserved: number;
  available: number;
}
export interface Reservation {
  id: string;
  productId: string;
  quantity: number;
  status: 'active' | 'confirmed' | 'cancelled';
  createdAt: string;
}
export interface Movement {
  id: string;
  productId: string;
  reservationId: string | null;
  kind: 'receipt' | 'reserved' | 'confirmed' | 'cancelled';
  quantity: number;
  physicalDelta: number;
  reservedDelta: number;
  createdAt: string;
}
export interface Page<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}
export type Command =
  | {
      kind: 'receipt';
      productId: string;
      quantity: number;
      key: string;
    }
  | {
      kind: 'reserve';
      productId: string;
      quantity: number;
      key: string;
    }
  | {
      kind: 'confirm';
      productId: string;
      reservationId: string;
      key: string;
    }
  | {
      kind: 'cancel';
      productId: string;
      reservationId: string;
      key: string;
    };

export class CommandFailure extends Error {
  readonly definitive: boolean;
  constructor(message: string, definitive: boolean) {
    super(message);
    this.definitive = definitive;
  }
}

function object(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null;
}
function guid(value: unknown): value is string {
  return (
    typeof value === 'string' &&
    /^[\da-f]{8}-[\da-f]{4}-[\da-f]{4}-[\da-f]{4}-[\da-f]{12}$/i.test(value)
  );
}
function integer(value: unknown): value is number {
  return (
    typeof value === 'number' &&
    Number.isInteger(value) &&
    value >= 0 &&
    value <= 2147483647
  );
}
function date(value: unknown): value is string {
  return typeof value === 'string' && Number.isFinite(Date.parse(value));
}
function reservation(value: unknown): value is Reservation {
  return (
    object(value) &&
    guid(value.id) &&
    guid(value.productId) &&
    integer(value.quantity) &&
    value.quantity > 0 &&
    typeof value.status === 'string' &&
    ['active', 'confirmed', 'cancelled'].includes(value.status) &&
    date(value.createdAt)
  );
}
function stock(value: unknown): value is Stock {
  return (
    object(value) &&
    guid(value.productId) &&
    integer(value.physical) &&
    integer(value.reserved) &&
    value.reserved <= value.physical &&
    value.available === value.physical - value.reserved
  );
}
function movement(value: unknown): value is Movement {
  if (
    !object(value) ||
    !guid(value.id) ||
    !guid(value.productId) ||
    !integer(value.quantity) ||
    value.quantity < 1 ||
    !date(value.createdAt)
  )
    return false;
  const quantity = value.quantity;
  if (value.kind === 'receipt')
    return (
      value.reservationId === null &&
      value.physicalDelta === quantity &&
      value.reservedDelta === 0
    );
  if (!guid(value.reservationId)) return false;
  return (
    (value.kind === 'reserved' &&
      value.physicalDelta === 0 &&
      value.reservedDelta === quantity) ||
    (value.kind === 'confirmed' &&
      value.physicalDelta === -quantity &&
      value.reservedDelta === -quantity) ||
    (value.kind === 'cancelled' &&
      value.physicalDelta === 0 &&
      value.reservedDelta === -quantity)
  );
}

async function read<T>(
  url: string,
  signal: AbortSignal,
  valid: (body: unknown) => body is T,
): Promise<T> {
  const response = await fetch(url, { signal });
  if (!response.ok)
    throw new Error('Unable to load inventory. Refresh and try again.');
  const body: unknown = await response.json();
  if (!valid(body)) throw new Error('Unexpected inventory response.');
  return body;
}

export function getStock(productId: string, signal: AbortSignal) {
  return read(
    `/api/inventory/products/${productId}`,
    signal,
    (body): body is Stock => stock(body) && body.productId === productId,
  );
}

export function getHistory<T extends Reservation | Movement>(
  productId: string,
  kind: 'reservations' | 'movements',
  page: number,
  signal: AbortSignal,
): Promise<Page<T>> {
  return read(
    `/api/inventory/products/${productId}/${kind}?page=${page}&pageSize=20`,
    signal,
    (body): body is Page<T> =>
      object(body) &&
      body.page === page &&
      body.pageSize === 20 &&
      integer(body.totalCount) &&
      Array.isArray(body.items) &&
      body.items.length <= 20 &&
      body.totalCount >= body.items.length &&
      new Set(
        body.items.map((item: unknown) => (object(item) ? item.id : null)),
      ).size === body.items.length &&
      body.items.every(
        (item: unknown) =>
          (kind === 'reservations' ? reservation(item) : movement(item)) &&
          (item as T).productId === productId,
      ),
  );
}

export function validCommand(
  value: unknown,
  productId: string,
): value is Command {
  if (
    !object(value) ||
    value.productId !== productId ||
    !guid(value.productId) ||
    typeof value.key !== 'string' ||
    !/^[A-Za-z0-9._:-]{1,128}$/.test(value.key)
  )
    return false;
  if (value.kind === 'receipt' || value.kind === 'reserve')
    return integer(value.quantity) && value.quantity > 0;
  return (
    (value.kind === 'confirm' || value.kind === 'cancel') &&
    guid(value.reservationId)
  );
}

export async function execute(command: Command): Promise<void> {
  let path: string;
  let body: object | undefined;
  if (command.kind === 'receipt') {
    path = `/api/inventory/products/${command.productId}/receipts`;
    body = { quantity: command.quantity };
  } else if (command.kind === 'reserve') {
    path = '/api/inventory/reservations';
    body = { productId: command.productId, quantity: command.quantity };
  } else {
    path = `/api/inventory/reservations/${command.reservationId}/${command.kind}`;
  }
  const response = await fetch(path, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      'Idempotency-Key': command.key,
    },
    body: body ? JSON.stringify(body) : undefined,
  });
  if ([400, 404, 409].includes(response.status)) {
    const message =
      response.status === 409
        ? 'Operation conflict: review available stock, reservation state and the operation key.'
        : response.status === 404
          ? 'Product or reservation no longer exists.'
          : 'Please check the quantity and operation details.';
    throw new CommandFailure(message, true);
  }
  if (response.status !== (command.kind === 'reserve' ? 201 : 200))
    throw new CommandFailure(
      'The operation outcome is uncertain. Retry the saved operation.',
      false,
    );
  const value: unknown = await response.json();
  const valid =
    command.kind === 'receipt'
      ? stock(value) && value.productId === command.productId
      : reservation(value) &&
        value.productId === command.productId &&
        (command.kind === 'reserve'
          ? value.quantity === command.quantity && value.status === 'active'
          : value.id === command.reservationId &&
            value.status ===
              (command.kind === 'confirm' ? 'confirmed' : 'cancelled'));
  if (!valid)
    throw new CommandFailure(
      'The operation outcome is uncertain. Retry the saved operation.',
      false,
    );
}
