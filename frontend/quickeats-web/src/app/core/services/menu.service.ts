import { Injectable } from '@angular/core'; 
import { environment } from '../../../environments/environment';
// We import Injectable so Angular can create and manage this service automatically.

import { HttpClient } from '@angular/common/http';
// We import HttpClient because it allows us to call Backend APIs.

import { Observable } from 'rxjs';
// We import Observable because API calls take time, so data is returned asynchronously.

import { MenuItem, UpdateMenuItemDto } from '../models/menu.model';
import { TrendingDish } from '../models/trending-dish.model';
// We import MenuItem so TypeScript knows the structure of menu data coming from the Backend.

@Injectable({
  providedIn: 'root'
// We write 'root' so Angular creates only one object of this service and shares it everywhere.
})

export class MenuService {
// We create a service because all API calling logic should be kept outside components.

  private apiUrl = `${environment.apiUrl}/Menu`;
// We store the API URL in one variable so if the Backend URL changes, we update it only once.

  constructor(private http: HttpClient) {}
// We inject HttpClient so Angular gives us an object to call APIs.
// We don't create HttpClient ourselves using new HttpClient().

  getMenus(): Observable<MenuItem[]> {
// We create this method to fetch all menu items from the Backend.
// Observable<MenuItem[]> means the API will return a list of MenuItem objects.

    return this.http.get<MenuItem[]>(this.apiUrl);
// We use GET because we only want to read data.
// We pass apiUrl because this is the endpoint that returns all menu items.
// MenuItem[] tells TypeScript what type of data we expect from the API.

  }

  getCategories(): Observable<string[]> {
    return this.http.get<string[]>(`${this.apiUrl}/categories`);
  }

  getTrendingDishes(count: number = 6): Observable<TrendingDish[]> {
    return this.http.get<TrendingDish[]>(`${this.apiUrl}/trending`, {
      params: { count }
    });
  }

  getMenuByRestaurantId(restaurantId: number): Observable<MenuItem[]> {
// We create this method because every restaurant has different menu items.
// restaurantId tells the Backend which restaurant's menu we need.

    const url = `${this.apiUrl}/restaurant/${restaurantId}`;
// We build the URL dynamically because restaurantId changes for every restaurant.

    return this.http.get<MenuItem[]>(url);
// We call the Backend using the generated URL.
// Backend returns only the menu items of that restaurant.

  }
// addMenu
// Save Menu.// Get One Menu.
// Read Menu By Id.
getMenuById(

  id: number

): Observable<MenuItem> {

  // Go to Backend.
  // Read One Menu.
  return this.http.get<MenuItem>(

    `${this.apiUrl}/${id}`

  );

}

// Update Menu.
// Save Updated Menu.
updateMenu(
  menu: MenuItem
): Observable<{ message: string }> {
  // Go to Backend.
  // Update Menu.
  return this.http.put<{ message: string }>(
    `${this.apiUrl}/${menu.id}`,
    menu
  );
}

// Update Menu using a DTO.
// This matches UpdateMenuDto in C#.
updateMenuData(
  id: number,
  dto: UpdateMenuItemDto
): Observable<{ message: string }> {
  return this.http.put<{ message: string }>(
    `${this.apiUrl}/${id}`,
    dto
  );
}

addMenu(
  menu: MenuItem
): Observable<{ message: string }> {
  // Send Menu.
  return this.http.post<{ message: string }>(
    this.apiUrl,
    menu
  );
}deleteMenu(

id:number

): Observable<{ message: string }> {

// Go to Backend.
// Delete Menu.
return this.http.delete<{ message: string }>(

`${this.apiUrl}/${id}`

);

}

// Toggle menu item availability (Available / Out of Stock).
toggleAvailability(id: number): Observable<{ message: string }> {

  return this.http.patch<{ message: string }>(`${this.apiUrl}/${id}/toggle-availability`, {});

}
}
