import { render, screen } from '@testing-library/react';
import { expect, it, vi } from 'vitest';
import { isNative } from '../api';
import { JitNotice, JitTag } from './JitRequired';

vi.mock('../api', () => ({ isNative: vi.fn(() => true) }));

it('marks Switch games as needing JIT on iPhone only', () => {
  const { rerender } = render(<><JitTag game="Legends: Z-A" /><JitNotice game="Legends: Z-A" /></>);
  expect(screen.getByText('JIT required')).toBeInTheDocument();
  expect(screen.getByRole('note', { name: 'JIT required' })).toHaveTextContent('StikDebug');
  rerender(<><JitTag game="X" /><JitNotice game="X" /></>);
  expect(screen.queryByText('JIT required')).toBeNull();
  vi.mocked(isNative).mockReturnValue(false);
  rerender(<><JitTag game="Shield" /><JitNotice game="Shield" /></>);
  expect(screen.queryByText('JIT required')).toBeNull();
});
