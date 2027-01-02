using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace BNBIntelligence {
 // Vector icons on a 24x24 grid. Shapes from Lucide (https://lucide.dev), ISC License:
 // Copyright (c) for portions of Lucide are held by Cole Bemis 2013-2022 as part of Feather (MIT). All other copyright (c) for Lucide are held by Lucide Contributors 2022.
 // Permission to use, copy, modify, and/or distribute this software for any purpose with or without fee is hereby granted, provided that the above copyright notice and this permission notice appear in all copies.
 // THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.
 public static class Icons {
  static readonly Dictionary<string,string> Shapes=new Dictionary<string,string>{
   {"search","M3 11a8 8 0 1 0 16 0a8 8 0 1 0 -16 0m21 21-4.3-4.3"},
   {"settings","M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2zM9 12a3 3 0 1 0 6 0a3 3 0 1 0 -6 0"},
   {"bell","M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9M10.3 21a1.94 1.94 0 0 0 3.4 0"},
   {"play","M6 3 20 12 6 21 6 3z"},
   {"pause","M15 4h2a1 1 0 0 1 1 1v14a1 1 0 0 1 -1 1h-2a1 1 0 0 1 -1 -1v-14a1 1 0 0 1 1 -1zM7 4h2a1 1 0 0 1 1 1v14a1 1 0 0 1 -1 1h-2a1 1 0 0 1 -1 -1v-14a1 1 0 0 1 1 -1z"},
   {"star","M11.525 2.295a.53.53 0 0 1 .95 0l2.31 4.679a2.123 2.123 0 0 0 1.595 1.16l5.166.756a.53.53 0 0 1 .294.904l-3.736 3.638a2.123 2.123 0 0 0-.611 1.878l.882 5.14a.53.53 0 0 1-.771.56l-4.618-2.428a2.122 2.122 0 0 0-1.973 0L6.396 21.01a.53.53 0 0 1-.77-.56l.881-5.139a2.122 2.122 0 0 0-.611-1.879L2.16 9.795a.53.53 0 0 1 .294-.906l5.165-.755a2.122 2.122 0 0 0 1.597-1.16z"},
   {"share","M18 8a3 3 0 1 0 0 -6a3 3 0 0 0 0 6M6 15a3 3 0 1 0 0 -6a3 3 0 0 0 0 6M18 22a3 3 0 1 0 0 -6a3 3 0 0 0 0 6M8.59 13.51 15.42 17.49M15.41 6.51 8.59 10.49"},
   {"copy","M10 8h10a2 2 0 0 1 2 2v10a2 2 0 0 1 -2 2h-10a2 2 0 0 1 -2 -2v-10a2 2 0 0 1 2 -2zM4 16c-1.1 0-2-.9-2-2V4c0-1.1.9-2 2-2h10c1.1 0 2 .9 2 2"},
   {"external-link","M15 3h6v6M10 14 21 3M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6"},
   {"filter","M22 3 2 3 10 12.46 10 19 14 21 14 12.46 22 3z"},
   {"snowflake","M2 12L22 12M12 2L12 22m20 16-4-4 4-4m4 8 4 4-4 4m16 4-4 4-4-4m8 20 4-4 4 4"},
   {"chevron-down","m6 9 6 6 6-6"},
   {"chevron-right","m9 18 6-6-6-6"},
   {"chevron-left","m15 18-6-6 6-6"},
   {"chevron-up","m18 15-6-6-6 6"},
   {"x","M18 6 6 18m6 6 12 12"},
   {"check","M20 6 9 17l-5-5"},
   {"circle-help","M2 12a10 10 0 1 0 20 0a10 10 0 1 0 -20 0M9.09 9a3 3 0 0 1 5.83 1c0 2-3 3-3 3M12 17h.01"},
   {"shield-check","M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1zm9 12 2 2 4-4"},
   {"shield-alert","M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1zM12 8v4M12 16h.01"},
   {"shield-question","M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1zM9.1 9a3 3 0 0 1 5.82 1c0 2-3 3-3 3M12 17h.01"},
   {"shield","M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z"},
   {"users","M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2M5 7a4 4 0 1 0 8 0a4 4 0 1 0 -8 0M22 21v-2a4 4 0 0 0-3-3.87M16 3.13a4 4 0 0 1 0 7.75"},
   {"user","M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2M8 7a4 4 0 1 0 8 0a4 4 0 1 0 -8 0"},
   {"user-round-cog","M2 21a8 8 0 0 1 10.434-7.62M5 8a5 5 0 1 0 10 0a5 5 0 1 0 -10 0M15 18a3 3 0 1 0 6 0a3 3 0 1 0 -6 0m19.5 14.3-.4.9m16.9 20.8-.4.9m21.7 19.5-.9-.4m15.2 16.9-.9-.4m21.7 16.5-.9.4m15.2 19.1-.9.4m19.5 21.7-.4-.9m16.9 15.2-.4-.9"},
   {"package","M11 21.73a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73zM12 22V12m3.3 7 7.703 4.734a2 2 0 0 0 1.994 0L20.7 7m7.5 4.27 9 5.15"},
   {"layers","m12.83 2.18a2 2 0 0 0-1.66 0L2.6 6.08a1 1 0 0 0 0 1.83l8.58 3.91a2 2 0 0 0 1.66 0l8.58-3.9a1 1 0 0 0 0-1.83Zm22 17.65-9.17 4.16a2 2 0 0 1-1.66 0L2 17.65m22 12.65-9.17 4.16a2 2 0 0 1-1.66 0L2 12.65"},
   {"eye","M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0M9 12a3 3 0 1 0 6 0a3 3 0 1 0 -6 0"},
   {"eye-off","M10.733 5.076a10.744 10.744 0 0 1 11.205 6.575 1 1 0 0 1 0 .696 10.747 10.747 0 0 1-1.444 2.49M14.084 14.158a3 3 0 0 1-4.242-4.242M17.479 17.499a10.75 10.75 0 0 1-15.417-5.151 1 1 0 0 1 0-.696 10.75 10.75 0 0 1 4.446-5.143m2 2 20 20"},
   {"crosshair","M2 12a10 10 0 1 0 20 0a10 10 0 1 0 -20 0M22 12L18 12M6 12L2 12M12 6L12 2M12 22L12 18"},
   {"percent","M19 5L5 19M4 6.5a2.5 2.5 0 1 0 5 0a2.5 2.5 0 1 0 -5 0M15 17.5a2.5 2.5 0 1 0 5 0a2.5 2.5 0 1 0 -5 0"},
   {"lock","M5 11h14a2 2 0 0 1 2 2v7a2 2 0 0 1 -2 2h-14a2 2 0 0 1 -2 -2v-7a2 2 0 0 1 2 -2zM7 11V7a5 5 0 0 1 10 0v4"},
   {"globe","M2 12a10 10 0 1 0 20 0a10 10 0 1 0 -20 0M12 2a14.5 14.5 0 0 0 0 20 14.5 14.5 0 0 0 0-20M2 12h20"},
   {"send","M14.536 21.686a.5.5 0 0 0 .937-.024l6.5-19a.496.496 0 0 0-.635-.635l-19 6.5a.5.5 0 0 0-.024.937l7.93 3.18a2 2 0 0 1 1.112 1.11zm21.854 2.147-10.94 10.939"},
   {"refresh-cw","M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8M21 3v5h-5M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16M8 16H3v5"},
   {"list","M3 12h.01M3 18h.01M3 6h.01M8 12h13M8 18h13M8 6h13"},
   {"layout-grid","M4 3h5a1 1 0 0 1 1 1v5a1 1 0 0 1 -1 1h-5a1 1 0 0 1 -1 -1v-5a1 1 0 0 1 1 -1zM15 3h5a1 1 0 0 1 1 1v5a1 1 0 0 1 -1 1h-5a1 1 0 0 1 -1 -1v-5a1 1 0 0 1 1 -1zM15 14h5a1 1 0 0 1 1 1v5a1 1 0 0 1 -1 1h-5a1 1 0 0 1 -1 -1v-5a1 1 0 0 1 1 -1zM4 14h5a1 1 0 0 1 1 1v5a1 1 0 0 1 -1 1h-5a1 1 0 0 1 -1 -1v-5a1 1 0 0 1 1 -1z"},
   {"table","M12 3v18M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1 -2 2h-14a2 2 0 0 1 -2 -2v-14a2 2 0 0 1 2 -2zM3 9h18M3 15h18"},
   {"chart-candlestick","M9 5v4M8 9h2a1 1 0 0 1 1 1v4a1 1 0 0 1 -1 1h-2a1 1 0 0 1 -1 -1v-4a1 1 0 0 1 1 -1zM9 15v2M17 3v2M16 5h2a1 1 0 0 1 1 1v6a1 1 0 0 1 -1 1h-2a1 1 0 0 1 -1 -1v-6a1 1 0 0 1 1 -1zM17 13v3M3 3v16a2 2 0 0 0 2 2h16"},
   {"chart-line","M3 3v16a2 2 0 0 0 2 2h16m19 9-5 5-4-4-3 3"},
   {"activity","M22 12h-2.48a2 2 0 0 0-1.93 1.46l-2.35 8.36a.25.25 0 0 1-.48 0L9.24 2.18a.25.25 0 0 0-.48 0l-2.35 8.36A2 2 0 0 1 4.49 12H2"},
   {"zap","M4 14a1 1 0 0 1-.78-1.63l9.9-10.2a.5.5 0 0 1 .86.46l-1.92 6.02A1 1 0 0 0 13 10h7a1 1 0 0 1 .78 1.63l-9.9 10.2a.5.5 0 0 1-.86-.46l1.92-6.02A1 1 0 0 0 11 14z"},
   {"triangle-alert","m21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3M12 9v4M12 17h.01"},
   {"info","M2 12a10 10 0 1 0 20 0a10 10 0 1 0 -20 0M12 16v-4M12 8h.01"},
   {"octagon-x","m15 9-6 6M2.586 16.726A2 2 0 0 1 2 15.312V8.688a2 2 0 0 1 .586-1.414l4.688-4.688A2 2 0 0 1 8.688 2h6.624a2 2 0 0 1 1.414.586l4.688 4.688A2 2 0 0 1 22 8.688v6.624a2 2 0 0 1-.586 1.414l-4.688 4.688a2 2 0 0 1-1.414.586H8.688a2 2 0 0 1-1.414-.586zm9 9 6 6"},
   {"wallet","M19 7V4a1 1 0 0 0-1-1H5a2 2 0 0 0 0 4h15a1 1 0 0 1 1 1v4h-3a2 2 0 0 0 0 4h3a1 1 0 0 0 1-1v-2a1 1 0 0 0-1-1M3 5v14a2 2 0 0 0 2 2h15a1 1 0 0 0 1-1v-4"},
   {"cpu","M6 4h12a2 2 0 0 1 2 2v12a2 2 0 0 1 -2 2h-12a2 2 0 0 1 -2 -2v-12a2 2 0 0 1 2 -2zM10 9h4a1 1 0 0 1 1 1v4a1 1 0 0 1 -1 1h-4a1 1 0 0 1 -1 -1v-4a1 1 0 0 1 1 -1zM15 2v2M15 20v2M2 15h2M2 9h2M20 15h2M20 9h2M9 2v2M9 20v2"},
   {"clock","M2 12a10 10 0 1 0 20 0a10 10 0 1 0 -20 0M12 6 12 12 16 14"},
   {"download","M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4M7 10 12 15 17 10M12 15L12 3"},
   {"folder","M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z"},
   {"plus","M5 12h14M12 5v14"},
   {"minus","M5 12h14"},
   {"trash-2","M3 6h18M19 6v14c0 1-1 2-2 2H7c-1 0-2-1-2-2V6M8 6V4c0-1 1-2 2-2h4c1 0 2 1 2 2v2M10 11L10 17M14 11L14 17"},
   {"pencil","M21.174 6.812a1 1 0 0 0-3.986-3.987L3.842 16.174a2 2 0 0 0-.5.83l-1.321 4.352a.5.5 0 0 0 .623.622l4.353-1.32a2 2 0 0 0 .83-.497zm15 5 4 4"},
   {"more-vertical","M11 12a1 1 0 1 0 2 0a1 1 0 1 0 -2 0M11 5a1 1 0 1 0 2 0a1 1 0 1 0 -2 0M11 19a1 1 0 1 0 2 0a1 1 0 1 0 -2 0"},
   {"arrow-up-down","m21 16-4 4-4-4M17 20V4m3 8 4-4 4 4M7 4v16"},
   {"panel-right","M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1 -2 2h-14a2 2 0 0 1 -2 -2v-14a2 2 0 0 1 2 -2zM15 3v18"},
   {"sliders-horizontal","M21 4L14 4M10 4L3 4M21 12L12 12M8 12L3 12M21 20L16 20M12 20L3 20M14 2L14 6M8 10L8 14M16 18L16 22"},
   {"history","M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8M3 3v5h5M12 7v5l4 2"},
   {"target","M2 12a10 10 0 1 0 20 0a10 10 0 1 0 -20 0M6 12a6 6 0 1 0 12 0a6 6 0 1 0 -12 0M10 12a2 2 0 1 0 4 0a2 2 0 1 0 -4 0"},
   {"trending-up","M22 7 13.5 15.5 8.5 10.5 2 17M16 7 22 7 22 13"},
   {"trending-down","M22 17 13.5 8.5 8.5 13.5 2 7M16 17 22 17 22 11"},
   {"droplets","M7 16.3c2.2 0 4-1.83 4-4.05 0-1.16-.57-2.26-1.71-3.19S7.29 6.75 7 5.3c-.29 1.45-1.14 2.84-2.29 3.76S3 11.1 3 12.25c0 2.22 1.8 4.05 4 4.05zM12.56 6.6A10.97 10.97 0 0 0 14 3.02c.5 2.5 2 4.9 4 6.5s3 3.5 3 5.5a6.98 6.98 0 0 1-11.91 4.97"},
   {"network","M17 16h4a1 1 0 0 1 1 1v4a1 1 0 0 1 -1 1h-4a1 1 0 0 1 -1 -1v-4a1 1 0 0 1 1 -1zM3 16h4a1 1 0 0 1 1 1v4a1 1 0 0 1 -1 1h-4a1 1 0 0 1 -1 -1v-4a1 1 0 0 1 1 -1zM10 2h4a1 1 0 0 1 1 1v4a1 1 0 0 1 -1 1h-4a1 1 0 0 1 -1 -1v-4a1 1 0 0 1 1 -1zM5 16v-3a1 1 0 0 1 1-1h12a1 1 0 0 1 1 1v3M12 12V8"},
   {"radar","M19.07 4.93A10 10 0 0 0 6.99 3.34M4 6h.01M2.29 9.62A10 10 0 1 0 21.31 8.35M16.24 7.76A6 6 0 1 0 8.23 16.67M12 18h.01M17.99 11.66A6 6 0 0 1 15.77 16.67M10 12a2 2 0 1 0 4 0a2 2 0 1 0 -4 0m13.41 10.59 5.66-5.66"},
   {"newspaper","M4 22h16a2 2 0 0 0 2-2V4a2 2 0 0 0-2-2H8a2 2 0 0 0-2 2v16a2 2 0 0 1-2 2ZM4 22a2 2 0 0 1-2-2v-9c0-1.1.9-2 2-2h2M18 14h-8M15 18h-5M10 6h8v4h-8V6Z"},
   {"flask-conical","M10 2v7.527a2 2 0 0 1-.211.896L4.72 20.55a1 1 0 0 0 .9 1.45h12.76a1 1 0 0 0 .9-1.45l-5.069-10.127A2 2 0 0 1 14 9.527V2M8.5 2h7M7 16h10"},
   {"circle-dot","M2 12a10 10 0 1 0 20 0a10 10 0 1 0 -20 0M11 12a1 1 0 1 0 2 0a1 1 0 1 0 -2 0"},
   {"save","M15.2 3a2 2 0 0 1 1.4.6l3.8 3.8a2 2 0 0 1 .6 1.4V19a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2zM17 21v-7a1 1 0 0 0-1-1H8a1 1 0 0 0-1 1v7M7 3v4a1 1 0 0 0 1 1h7"},
   {"rotate-ccw","M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8M3 3v5h5"},
   {"ban","M2 12a10 10 0 1 0 20 0a10 10 0 1 0 -20 0m4.9 4.9 14.2 14.2"},
   {"maximize-2","M15 3 21 3 21 9M9 21 3 21 3 15M21 3L14 10M3 21L10 14"},
   {"link","M10 13a5 5 0 0 0 7.54.54l3-3a5 5 0 0 0-7.07-7.07l-1.72 1.71M14 11a5 5 0 0 0-7.54-.54l-3 3a5 5 0 0 0 7.07 7.07l1.71-1.71"},
   {"boxes","M2.97 12.92A2 2 0 0 0 2 14.63v3.24a2 2 0 0 0 .97 1.71l3 1.8a2 2 0 0 0 2.06 0L12 19v-5.5l-5-3-4.03 2.42Zm7 16.5-4.74-2.85m7 16.5 5-3M7 16.5v5.17M12 13.5V19l3.97 2.38a2 2 0 0 0 2.06 0l3-1.8a2 2 0 0 0 .97-1.71v-3.24a2 2 0 0 0-.97-1.71L17 10.5l-5 3Zm17 16.5-5-3m17 16.5 4.74-2.85M17 16.5v5.17M7.97 4.42A2 2 0 0 0 7 6.13v4.37l5 3 5-3V6.13a2 2 0 0 0-.97-1.71l-3-1.8a2 2 0 0 0-2.06 0l-3 1.8ZM12 8 7.26 5.15m12 8 4.74-2.85M12 13.5V8"},
   {"chef-hat","M17 21a1 1 0 0 0 1-1v-5.35c0-.457.316-.844.727-1.041a4 4 0 0 0-2.134-7.589 5 5 0 0 0-9.186 0 4 4 0 0 0-2.134 7.588c.411.198.727.585.727 1.041V20a1 1 0 0 0 1 1ZM6 17h12"},
   {"arrow-right","M5 12h14m12 5 7 7-7 7"},
   {"columns-3","M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1 -2 2h-14a2 2 0 0 1 -2 -2v-14a2 2 0 0 1 2 -2zM9 3v18M15 3v18"},
   {"bot","M12 8V4H8M6 8h12a2 2 0 0 1 2 2v8a2 2 0 0 1 -2 2h-12a2 2 0 0 1 -2 -2v-8a2 2 0 0 1 2 -2zM2 14h2M20 14h2M15 13v2M9 13v2"},
  };
  static readonly Dictionary<string,Bitmap> Cache=new Dictionary<string,Bitmap>();
  public static int Cached{get{return Cache.Count;}}
  public static bool Has(string name){return Shapes.ContainsKey(name);}
  internal static string Shape(string name){return Shapes[name];}
  public static IEnumerable<string> Names{get{return Shapes.Keys;}}
  // Each icon is drawn once per size and color; after that it is only copied.
  public static void Paint(Graphics g,string name,int x,int y,double size,Color color,bool filled=false){
   if(g==null)return;int px=Math.Max(8,Theme.S(size));string key=name+"|"+px+"|"+color.ToArgb()+(filled?"|f":"");Bitmap b;
   if(!Cache.TryGetValue(key,out b)){
    if(Cache.Count>600){foreach(var old in Cache.Values)old.Dispose();Cache.Clear();}
    b=new Bitmap(px,px);
    using(var c=Graphics.FromImage(b))using(var path=Parse(Shapes[name]))using(var pen=new Pen(color,1.9f)){
     c.SmoothingMode=SmoothingMode.AntiAlias;c.PixelOffsetMode=PixelOffsetMode.HighQuality;c.ScaleTransform(px/24f,px/24f);pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
     if(filled)using(var fill=new SolidBrush(color))c.FillPath(fill,path);
     c.DrawPath(pen,path);
    }
    Cache[key]=b;
   }
   g.DrawImage(b,new Rectangle(x,y,px,px),0,0,px,px,GraphicsUnit.Pixel);
  }

  // Minimal SVG path reader: M L H V C S Q A Z. Each m starts a separate shape, so it is always absolute.
  internal static GraphicsPath Parse(string d){
   var path=new GraphicsPath();int i=0;char cmd=' ';float x=0,y=0,sx=0,sy=0,cx=0,cy=0;
   while(true){
    while(i<d.Length&&(d[i]==' '||d[i]==','))i++;if(i>=d.Length)break;
    if(char.IsLetter(d[i]))cmd=d[i++];
    bool rel=char.IsLower(cmd);float ox=rel?x:0,oy=rel?y:0;char previous=char.ToUpperInvariant(cmd);
    switch(previous){
     case 'M':x=Number(d,ref i);y=Number(d,ref i);sx=x;sy=y;path.StartFigure();cmd=rel?'l':'L';break;
     case 'L':{float a=ox+Number(d,ref i),b=oy+Number(d,ref i);path.AddLine(x,y,a,b);x=a;y=b;break;}
     case 'H':{float a=ox+Number(d,ref i);path.AddLine(x,y,a,y);x=a;break;}
     case 'V':{float b=oy+Number(d,ref i);path.AddLine(x,y,x,b);y=b;break;}
     case 'C':{float a=ox+Number(d,ref i),b=oy+Number(d,ref i);cx=ox+Number(d,ref i);cy=oy+Number(d,ref i);float e=ox+Number(d,ref i),f=oy+Number(d,ref i);path.AddBezier(x,y,a,b,cx,cy,e,f);x=e;y=f;break;}
     case 'S':{float a=2*x-cx,b=2*y-cy;cx=ox+Number(d,ref i);cy=oy+Number(d,ref i);float e=ox+Number(d,ref i),f=oy+Number(d,ref i);path.AddBezier(x,y,a,b,cx,cy,e,f);x=e;y=f;break;}
     case 'Q':{float a=ox+Number(d,ref i),b=oy+Number(d,ref i),e=ox+Number(d,ref i),f=oy+Number(d,ref i);path.AddBezier(x,y,x+(a-x)*2/3,y+(b-y)*2/3,e+(a-e)*2/3,f+(b-f)*2/3,e,f);x=e;y=f;break;}
     case 'A':{float rx=Number(d,ref i),ry=Number(d,ref i),turn=Number(d,ref i);bool large=Flag(d,ref i),sweep=Flag(d,ref i);float e=ox+Number(d,ref i),f=oy+Number(d,ref i);Arc(path,x,y,rx,ry,turn,large,sweep,e,f);x=e;y=f;break;}
     case 'Z':path.CloseFigure();x=sx;y=sy;break;
     default:throw new FormatException("Icone invalido: "+cmd);
    }
    if(previous!='C'&&previous!='S'){cx=x;cy=y;}
   }
   return path;
  }
  static bool Flag(string d,ref int i){while(d[i]==' '||d[i]==',')i++;return d[i++]=='1';}
  static float Number(string d,ref int i){
   while(d[i]==' '||d[i]==',')i++;int from=i;if(d[i]=='-'||d[i]=='+')i++;bool dot=false;
   while(i<d.Length&&(char.IsDigit(d[i])||(d[i]=='.'&&!dot))){if(d[i]=='.')dot=true;i++;}
   return float.Parse(d.Substring(from,i-from),NumberStyles.Float,CultureInfo.InvariantCulture);
  }
  static void Arc(GraphicsPath path,double x1,double y1,double rx,double ry,double turn,bool large,bool sweep,double x2,double y2){
   if(rx==0||ry==0||(x1==x2&&y1==y2)){path.AddLine((float)x1,(float)y1,(float)x2,(float)y2);return;}
   double phi=turn*Math.PI/180,cos=Math.Cos(phi),sin=Math.Sin(phi),dx=(x1-x2)/2,dy=(y1-y2)/2,px=cos*dx+sin*dy,py=-sin*dx+cos*dy;
   double grow=px*px/(rx*rx)+py*py/(ry*ry);if(grow>1){rx*=Math.Sqrt(grow);ry*=Math.Sqrt(grow);}
   double root=Math.Sqrt(Math.Max(0,(rx*rx*ry*ry-rx*rx*py*py-ry*ry*px*px)/(rx*rx*py*py+ry*ry*px*px)))*(large==sweep?-1:1);
   double ux=root*rx*py/ry,uy=-root*ry*px/rx,cx=cos*ux-sin*uy+(x1+x2)/2,cy=sin*ux+cos*uy+(y1+y2)/2;
   double from=Math.Atan2((py-uy)/ry,(px-ux)/rx),span=Math.Atan2((-py-uy)/ry,(-px-ux)/rx)-from;
   if(sweep&&span<0)span+=2*Math.PI;else if(!sweep&&span>0)span-=2*Math.PI;
   int parts=Math.Max(1,(int)Math.Ceiling(Math.Abs(span)/(Math.PI/2)-1e-6));double step=span/parts,k=4.0/3*Math.Tan(step/4);
   for(int n=0;n<parts;n++){
    double a=from+n*step,b=a+step;
    double ax=Math.Cos(a),ay=Math.Sin(a),bx=Math.Cos(b),by=Math.Sin(b);
    Func<double,double,PointF> at=(u,v)=>new PointF((float)(cos*u*rx-sin*v*ry+cx),(float)(sin*u*rx+cos*v*ry+cy));
    path.AddBezier(at(ax,ay),at(ax-k*ay,ay+k*ax),at(bx+k*by,by-k*bx),at(bx,by));
   }
  }
 }
}
