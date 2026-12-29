import GoogleMaps
import Shared

@MainActor
final class GoogleMapMaker: @preconcurrency IosMapMaker {
    let hasKey: Bool

    init() {
        let key = Bundle.main.object(forInfoDictionaryKey: "GoogleMapsKey") as? String ?? ""
        hasKey = !key.isEmpty && GMSServices.provideAPIKey(key)
    }

    func create(place: MapPlace, watcher: MapWatcher) -> IosMap {
        GoogleMap(place: place, watcher: watcher)
    }
}

@MainActor
final class GoogleMap: NSObject, @preconcurrency IosMap, @preconcurrency GMSMapViewDelegate {
    private let map: GMSMapView
    private let watcher: MapWatcher
    private var shownPoints: [MapPoint] = []

    var view: UIView { map }

    init(place: MapPlace, watcher: MapWatcher) {
        let options = GMSMapViewOptions()
        options.camera = GMSCameraPosition(
            latitude: place.latitude,
            longitude: place.longitude,
            zoom: Float(place.zoom)
        )
        map = GMSMapView(options: options)
        self.watcher = watcher
        super.init()
        map.delegate = self
    }

    func show(setUp: MapSetUp) {
        map.isMyLocationEnabled = setUp.showsPerson
        map.overrideUserInterfaceStyle = setUp.isDark ? .dark : .light

        if setUp.follows {
            map.animate(
                toLocation: CLLocationCoordinate2D(latitude: setUp.place.latitude, longitude: setUp.place.longitude)
            )
        }

        if setUp.points == shownPoints { return }
        shownPoints = setUp.points
        map.clear()

        for point in setUp.points {
            let marker = GMSMarker()
            marker.position = CLLocationCoordinate2D(latitude: point.latitude, longitude: point.longitude)
            marker.title = point.title
            marker.map = map
        }
    }

    func mapView(_ mapView: GMSMapView, idleAt position: GMSCameraPosition) {
        watcher.moved(
            place: MapPlace(
                latitude: position.target.latitude,
                longitude: position.target.longitude,
                zoom: Double(position.zoom)
            )
        )
    }
}
