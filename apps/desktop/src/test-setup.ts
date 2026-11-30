import '@testing-library/jest-dom/vitest';
import { configure } from '@testing-library/react';
import { vi } from 'vitest';
// The default 1 s wait for findBy*/waitFor is too short for the long setup tests on
// slower machines such as GitHub's runners; a real failure still fails, only later.
configure({ asyncUtilTimeout: 5000 });
Object.defineProperty(window, 'matchMedia', { value: vi.fn().mockImplementation(() => ({ matches: false, addEventListener: vi.fn(), removeEventListener: vi.fn() })) });
HTMLDialogElement.prototype.showModal = function () { this.setAttribute('open', ''); };
HTMLDialogElement.prototype.close = function () { this.removeAttribute('open'); };
