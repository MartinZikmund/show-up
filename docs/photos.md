# Program photos

Every program wears a black and white photo washed in its own colour. There are twelve photos for the whole catalog, bundled in
`src/ShowUp/Assets/Photos`, so the app looks the same offline.

## Which program gets which photo

`ProgramPhotos` in Core decides, and gives a key such as `ropes`:

1. The program's own entry in `ProgramPhotos`, if it has one.
2. Otherwise the kind it trains most: cardio `jump`, strength `barbell`, yoga and stretching `yoga`, abs `pushup`. Rest, recovery and
   optional sessions don't count. A tie goes to the kind that comes first in the schedule. This also covers people's own schedules.
3. Otherwise `ropes`.

## The picture

`TintedPhoto` (`src/ShowUp/Controls`) stacks, from the bottom:

- the program's colour, which shows while a photo loads or when it's missing,
- the photo, cropped to its right and top, where the person is,
- the colour again at 42%, or 82% when `IsFlooded` (a finished day),
- a black shade: from the bottom for `Tile`, also from the left and the top for `Hero`.

The colour is `ProgramPalette.Deep`: the accent, darkened only until white text on it reaches 4.5:1. High contrast shows a plain
framed box in system colours instead.

## Where they come from

Real photos by real photographers, all from [StockSnap](https://stocksnap.io), all CC0. Each one is credited in
[`THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md) and in the app under Settings → About → Credits. The originals (about 80 MB) are not in
the repository; the notices link to every one.

## Add or replace a photo

1. Pick a photo that allows redistribution in a public repository (see [playful-assets.md](playful-assets.md#which-licenses-are-allowed)). No
   generated pictures. Prefer people from behind, in silhouette or far away: a license covers the photographer's rights, not those of the
   person in the picture.
2. Download the original into a scratch folder and add a line to `PHOTOS` in `tools/prepare-photos.py`: author, page and crop. Put the person
   right of the centre and near the top, because a narrow space shows the right side and a wide one the top.
3. Run `python tools/prepare-photos.py <folder with the originals>` (needs Pillow). It crops, turns the picture black and white, evens out the
   brightness, dims it until white text is safe on it, and keeps each file under 80 KB.
4. Paste the rows it prints into `THIRD-PARTY-NOTICES.md`.
5. Add the key to `ProgramPhotos.Keys`, the credit to `Credits.Photos`, and its name (`Photo_<key>`) to both `Resources.resw` files.

`ProgramPhotosTests` and `ThirdPartyNoticesTests` fail if a photo is missing, unknown, too big, not credited, or changed without a new checksum.
