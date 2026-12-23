import { useEffect, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import { createProduct, listProducts } from './api';
import type { Product, ProductPage } from './api';
import InventoryPanel from '../inventory/InventoryPanel';

const currency = new Intl.NumberFormat('pt-BR', {
  style: 'currency',
  currency: 'BRL',
});

export default function ProductsPage() {
  const [catalog, setCatalog] = useState<ProductPage | null>(null);
  const [page, setPage] = useState(1);
  const [revision, setRevision] = useState(0);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState('');
  const [saveError, setSaveError] = useState('');
  const [notice, setNotice] = useState('');
  const [saving, setSaving] = useState(false);
  const pending = useRef(false);
  const [selectedProduct, setSelectedProduct] = useState<Product | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    listProducts(page, controller.signal)
      .then((result) => {
        if (!controller.signal.aborted) {
          setCatalog(result);
          setLoadError('');
        }
      })
      .catch(() => {
        if (!controller.signal.aborted)
          setLoadError('Unable to load products. Please try again.');
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [page, revision]);

  function refresh(nextPage = page) {
    setLoading(true);
    setLoadError('');
    setPage(nextPage);
    setRevision((value) => value + 1);
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending.current) return;
    const form = event.currentTarget;
    const fields = new FormData(form);
    pending.current = true;
    setSaving(true);
    setSaveError('');
    setNotice('');
    try {
      await createProduct({
        sku: String(fields.get('sku')),
        name: String(fields.get('name')),
        price: Number(fields.get('price')),
      });
      form.reset();
      setNotice('Product added.');
      refresh(1);
    } catch (error) {
      setSaveError(
        error instanceof Error &&
          !(error instanceof TypeError) &&
          !(error instanceof SyntaxError)
          ? error.message
          : 'Unable to save product. Please try again.',
      );
    } finally {
      pending.current = false;
      setSaving(false);
    }
  }

  return (
    <>
      <header className="masthead">
        <a href="/" className="brand">
          <span className="brand-mark">O</span>OrderFlow
        </a>
        <span className="environment">LOCAL WORKSPACE</span>
      </header>
      <main>
        <div className="page-heading">
          <div>
            <p className="eyebrow">CATALOG / PRODUCTS</p>
            <h1>Product catalog</h1>
            <p className="intro">Build the foundation of every order.</p>
          </div>
          <span className="count">{catalog?.totalCount ?? '—'} products</span>
        </div>
        <div className="workspace">
          <section className="panel form-panel" aria-labelledby="new-product">
            <p className="eyebrow">01 / REGISTER</p>
            <h2 id="new-product">Add a product</h2>
            <p>Keep your catalog clear and consistent. Every SKU is unique.</p>
            <form
              onSubmit={(event) => {
                void submit(event);
              }}
            >
              <fieldset disabled={saving}>
                <label htmlFor="sku">SKU</label>
                <input
                  id="sku"
                  name="sku"
                  required
                  maxLength={32}
                  pattern="[A-Za-z0-9][A-Za-z0-9_-]{0,31}"
                  placeholder="e.g. KEY-001"
                />
                <small>Letters, numbers, hyphens and underscores.</small>
                <label htmlFor="name">Name</label>
                <input
                  id="name"
                  name="name"
                  required
                  maxLength={120}
                  placeholder="e.g. Mechanical keyboard"
                />
                <label htmlFor="price">Price (BRL)</label>
                <input
                  id="price"
                  name="price"
                  type="number"
                  required
                  min="0.01"
                  max="99999999.99"
                  step="0.01"
                  placeholder="0.00"
                />
                <button className="primary" type="submit">
                  {saving ? 'Saving…' : 'Add product'}
                </button>
              </fieldset>
              {saveError && (
                <p className="error" role="alert">
                  {saveError}
                </p>
              )}
              {notice && (
                <p className="notice" role="status">
                  {notice}
                </p>
              )}
            </form>
          </section>
          <section
            className="panel catalog-panel"
            aria-labelledby="catalog-heading"
          >
            <div className="section-heading">
              <div>
                <p className="eyebrow">02 / BROWSE</p>
                <h2 id="catalog-heading">Your products</h2>
              </div>
              <span className="currency-label">PRICES IN BRL</span>
            </div>
            {loading ? (
              <p role="status" className="empty">
                Loading products…
              </p>
            ) : loadError ? (
              <div className="empty">
                <p role="alert" className="error">
                  {loadError}
                </p>
                <button onClick={() => refresh()}>Retry</button>
              </div>
            ) : catalog?.items.length === 0 ? (
              <div className="empty">
                <span className="empty-symbol" aria-hidden="true">
                  ◇
                </span>
                <h3>No products yet.</h3>
                <p>Add your first product to start building your catalog.</p>
              </div>
            ) : (
              <>
                <div className="table-scroll">
                  <table>
                    <caption className="sr-only">Registered products</caption>
                    <thead>
                      <tr>
                        <th>Product</th>
                        <th>SKU</th>
                        <th className="price">Price</th>
                        <th>Inventory</th>
                      </tr>
                    </thead>
                    <tbody>
                      {catalog?.items.map((product) => (
                        <tr key={product.id}>
                          <td className="product-name">{product.name}</td>
                          <td>
                            <code>{product.sku}</code>
                          </td>
                          <td className="price">
                            {currency.format(product.price)}
                          </td>
                          <td>
                            <button
                              aria-label={`Stock for ${product.sku}`}
                              onClick={() => setSelectedProduct(product)}
                            >
                              Manage stock
                            </button>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
                <nav className="pagination" aria-label="Catalog pages">
                  <span>Page {page}</span>
                  <div>
                    <button
                      disabled={page === 1}
                      onClick={() => refresh(page - 1)}
                    >
                      Previous
                    </button>
                    <button
                      disabled={
                        !catalog ||
                        page * catalog.pageSize >= catalog.totalCount
                      }
                      onClick={() => refresh(page + 1)}
                    >
                      Next
                    </button>
                  </div>
                </nav>
              </>
            )}
          </section>
        </div>
        {selectedProduct && (
          <InventoryPanel
            key={selectedProduct.id}
            product={selectedProduct}
            onClose={() => setSelectedProduct(null)}
          />
        )}
        <footer>
          OrderFlow <span>Order Management &amp; Processing Platform</span>
        </footer>
      </main>
    </>
  );
}
