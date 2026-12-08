import { resolveImageUrl } from './image-url.util';
import { environment } from '../../../environments/environment';

describe('resolveImageUrl', () => {
  const originalProduction = environment.production;
  const originalApiUrl = environment.apiUrl;

  afterEach(() => {
    environment.production = originalProduction;
    environment.apiUrl = originalApiUrl;
  });

  it('preserves relative /uploads paths in local development for Angular proxy', () => {
    environment.production = false;
    environment.apiUrl = 'http://localhost:5243/api';

    expect(resolveImageUrl('/uploads/menu/item.jpg')).toBe('/uploads/menu/item.jpg');
    expect(resolveImageUrl('uploads/profile/user.png')).toBe('/uploads/profile/user.png');
  });

  it('prefixes backend origin in production for /uploads paths while leaving absolute/data URLs unchanged', () => {
    environment.production = true;
    environment.apiUrl = 'https://quickeats.somee.com/api';

    expect(resolveImageUrl('/uploads/menu/item.jpg')).toBe('https://quickeats.somee.com/uploads/menu/item.jpg');
    expect(resolveImageUrl('data:image/png;base64,abc')).toBe('data:image/png;base64,abc');
    expect(resolveImageUrl('https://cdn.example.com/a.jpg')).toBe('https://cdn.example.com/a.jpg');
  });
});
