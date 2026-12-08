import { Pipe, PipeTransform } from '@angular/core';
import { resolveImageUrl } from '../../core/utils/image-url.util';

@Pipe({
  name: 'imageUrl',
  standalone: true
})
export class ImageUrlPipe implements PipeTransform {
  transform(value?: string | null): string {
    return resolveImageUrl(value);
  }
}
