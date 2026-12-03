export interface Product {
  id: string;
  sku: string;
  name: string;
  price: number;
}
export interface ProductPage {
  items: Product[];
  page: number;
  pageSize: number;
  totalCount: number;
}

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null;
}

function isProduct(value: unknown): value is Product {
  return (
    isObject(value) &&
    typeof value.id === 'string' &&
    typeof value.sku === 'string' &&
    typeof value.name === 'string' &&
    typeof value.price === 'number' &&
    Number.isFinite(value.price) &&
    value.price > 0
  );
}

export async function listProducts(
  page: number,
  signal: AbortSignal,
): Promise<ProductPage> {
  const response = await fetch(`/api/products?page=${page}&pageSize=20`, {
    signal,
  });
  if (!response.ok)
    throw new Error('Unable to load products. Please try again.');
  const body: unknown = await response.json();
  if (
    !isObject(body) ||
    !Array.isArray(body.items) ||
    !body.items.every(isProduct) ||
    !Number.isInteger(body.page) ||
    (body.page as number) < 1 ||
    !Number.isInteger(body.pageSize) ||
    (body.pageSize as number) < 1 ||
    !Number.isInteger(body.totalCount) ||
    (body.totalCount as number) < 0
  )
    throw new Error('Unexpected product response.');
  return body as unknown as ProductPage;
}

export async function createProduct(
  input: Omit<Product, 'id'>,
): Promise<Product> {
  const response = await fetch('/api/products', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(input),
  });
  if (response.status === 409)
    throw new Error('SKU already exists. Choose a different SKU.');
  if (response.status === 400) {
    const body: unknown = await response.json();
    const messages =
      isObject(body) && isObject(body.errors)
        ? Object.values(body.errors)
            .flat()
            .filter((value): value is string => typeof value === 'string')
        : [];
    throw new Error(messages.join(' ') || 'Please check the product fields.');
  }
  if (!response.ok)
    throw new Error('Unable to save product. Please try again.');
  const body: unknown = await response.json();
  if (!isProduct(body)) throw new Error('Unexpected product response.');
  return body;
}
