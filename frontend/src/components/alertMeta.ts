import type { Alert, AlertStatus, AlertType, BehaviorKind } from '../data/types'
import { IconBolt, IconBrake, IconFuel, IconGauge, IconSignalOff, type Icon } from './ui/icons'

export const typeLabel: Record<AlertType, string> = {
  possible_fuel_loss: 'Possible fuel loss',
  high_consumption: 'High consumption',
  driving_behavior: 'Driving behavior',
  sensor_check: 'Sensor check',
}
const behaviorLabel: Record<BehaviorKind, string> = { overspeed: 'Overspeed', harsh_braking: 'Harsh braking', high_rpm: 'High RPM' }

export const alertTitle = (a: Alert) => (a.type === 'driving_behavior' && a.behavior ? behaviorLabel[a.behavior] : typeLabel[a.type])

export const alertIcon = (a: Alert): Icon => {
  if (a.type === 'possible_fuel_loss') return IconFuel
  if (a.type === 'high_consumption') return IconFuel
  if (a.type === 'sensor_check') return IconSignalOff
  return a.behavior === 'harsh_braking' ? IconBrake : a.behavior === 'high_rpm' ? IconBolt : IconGauge
}

export const statusLabel: Record<AlertStatus, string> = { new: 'New', under_review: 'In review', confirmed: 'Confirmed', dismissed: 'Dismissed' }
export const isOpen = (a: Alert) => a.status === 'new' || a.status === 'under_review'
